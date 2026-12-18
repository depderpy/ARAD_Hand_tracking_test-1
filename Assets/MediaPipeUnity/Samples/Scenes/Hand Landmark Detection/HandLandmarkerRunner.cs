// Copyright (c) 2023 homuler
//
// Use of this source code is governed by an MIT-style
// license that can be found in the LICENSE file or at
// https://opensource.org/licenses/MIT.

using System.Collections;
using Mediapipe.Tasks.Vision.HandLandmarker;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mediapipe.Unity.Sample.HandLandmarkDetection
{
  public class HandLandmarkerRunner : VisionTaskApiRunner<HandLandmarker>
  {
    [SerializeField] private HandLandmarkerResultAnnotationController _handLandmarkerResultAnnotationController;

    private Experimental.TextureFramePool _textureFramePool;

    public readonly HandLandmarkDetectionConfig config = new HandLandmarkDetectionConfig();

    private readonly object _palmlock = new object();

    private bool _haspalmcenter = false;

    private float palmX;
    private float palmY;  
    private float palmZ;

    private readonly Vector3[] _landmarks = new Vector3[21];
    private bool _hasLandmarks = false;

    public bool TryGetLandmarks(Vector3[] buffer)
    {
      lock (_palmlock)
      {
        if (!_hasLandmarks || buffer == null || buffer.Length < 21)
        {
          return false;
        }

        System.Array.Copy(_landmarks, buffer, 21);
        return true;
      }
    }

    private readonly Vector3[] _worldlandmarks = new Vector3[21];
    private bool _hasWorldLandmarks = false;
    private bool _isRightHand = false;

    public bool TryGetHandPose(Vector3[] worldbuffer, out bool isRightHand)
    {
      lock(_palmlock)
      {
        isRightHand = _isRightHand;

        if(!_hasWorldLandmarks || worldbuffer == null || worldbuffer.Length < 21)
        {
          return false;
        } 

        System.Array.Copy(_worldlandmarks, worldbuffer, 21);
        return true;
      }
    }

    public bool TryGetPalmCenter(out Vector3 palmCenter)
    {
      lock(_palmlock)
      {
        palmCenter = new Vector3(palmX, palmY, palmZ);

        return _haspalmcenter;
      }
    }

    public override void Stop()
    {
      base.Stop();
      _textureFramePool?.Dispose();
      _textureFramePool = null;
    }

    protected override IEnumerator Run()
    {
      Debug.Log($"Delegate = {config.Delegate}");
      Debug.Log($"Image Read Mode = {config.ImageReadMode}");
      Debug.Log($"Running Mode = {config.RunningMode}");
      Debug.Log($"NumHands = {config.NumHands}");
      Debug.Log($"MinHandDetectionConfidence = {config.MinHandDetectionConfidence}");
      Debug.Log($"MinHandPresenceConfidence = {config.MinHandPresenceConfidence}");
      Debug.Log($"MinTrackingConfidence = {config.MinTrackingConfidence}");

      yield return AssetLoader.PrepareAssetAsync(config.ModelPath);

      var options = config.GetHandLandmarkerOptions(config.RunningMode == Tasks.Vision.Core.RunningMode.LIVE_STREAM ? OnHandLandmarkDetectionOutput : null);
      taskApi = HandLandmarker.CreateFromOptions(options, GpuManager.GpuResources);
      var imageSource = ImageSourceProvider.ImageSource;

      yield return imageSource.Play();

      if (!imageSource.isPrepared)
      {
        Debug.LogError("Failed to start ImageSource, exiting...");
        yield break;
      }

      // Use RGBA32 as the input format.
      // TODO: When using GpuBuffer, MediaPipe assumes that the input format is BGRA, so maybe the following code needs to be fixed.
      _textureFramePool = new Experimental.TextureFramePool(imageSource.textureWidth, imageSource.textureHeight, TextureFormat.RGBA32, 10);

      // NOTE: The screen will be resized later, keeping the aspect ratio.
      screen.Initialize(imageSource);

      SetupAnnotationController(_handLandmarkerResultAnnotationController, imageSource);

      var transformationOptions = imageSource.GetTransformationOptions();
      var flipHorizontally = transformationOptions.flipHorizontally;
      var flipVertically = transformationOptions.flipVertically;
      var imageProcessingOptions = new Tasks.Vision.Core.ImageProcessingOptions(rotationDegrees: (int)transformationOptions.rotationAngle);

      AsyncGPUReadbackRequest req = default;
      var waitUntilReqDone = new WaitUntil(() => req.done);
      var waitForEndOfFrame = new WaitForEndOfFrame();
      var result = HandLandmarkerResult.Alloc(options.numHands);

      // NOTE: we can share the GL context of the render thread with MediaPipe (for now, only on Android)
      var canUseGpuImage = SystemInfo.graphicsDeviceType == GraphicsDeviceType.OpenGLES3 && GpuManager.GpuResources != null;
      using var glContext = canUseGpuImage ? GpuManager.GetGlContext() : null;

      while (true)
      {
        if (isPaused)
        {
          yield return new WaitWhile(() => isPaused);
        }

        if (!_textureFramePool.TryGetTextureFrame(out var textureFrame))
        {
          yield return new WaitForEndOfFrame();
          continue;
        }

        // Build the input Image
        Image image;
        switch (config.ImageReadMode)
        {
          case ImageReadMode.GPU:
            if (!canUseGpuImage)
            {
              throw new System.Exception("ImageReadMode.GPU is not supported");
            }
            textureFrame.ReadTextureOnGPU(imageSource.GetCurrentTexture(), flipHorizontally, flipVertically);
            image = textureFrame.BuildGPUImage(glContext);
            // TODO: Currently we wait here for one frame to make sure the texture is fully copied to the TextureFrame before sending it to MediaPipe.
            // This usually works but is not guaranteed. Find a proper way to do this. See: https://github.com/homuler/MediaPipeUnityPlugin/pull/1311
            yield return waitForEndOfFrame;
            break;
          case ImageReadMode.CPU:
            yield return waitForEndOfFrame;
            textureFrame.ReadTextureOnCPU(imageSource.GetCurrentTexture(), flipHorizontally, flipVertically);
            image = textureFrame.BuildCPUImage();
            textureFrame.Release();
            break;
          case ImageReadMode.CPUAsync:
          default:
            req = textureFrame.ReadTextureAsync(imageSource.GetCurrentTexture(), flipHorizontally, flipVertically);
            yield return waitUntilReqDone;

            if (req.hasError)
            {
              Debug.LogWarning($"Failed to read texture from the image source");
              continue;
            }
            image = textureFrame.BuildCPUImage();
            textureFrame.Release();
            break;
        }

        switch (taskApi.runningMode)
        {
          case Tasks.Vision.Core.RunningMode.IMAGE:
            if (taskApi.TryDetect(image, imageProcessingOptions, ref result))
            {
              _handLandmarkerResultAnnotationController.DrawNow(result);
            }
            else
            {
              _handLandmarkerResultAnnotationController.DrawNow(default);
            }
            break;
          case Tasks.Vision.Core.RunningMode.VIDEO:
            if (taskApi.TryDetectForVideo(image, GetCurrentTimestampMillisec(), imageProcessingOptions, ref result))
            {
              _handLandmarkerResultAnnotationController.DrawNow(result);
            }
            else
            {
              _handLandmarkerResultAnnotationController.DrawNow(default);
            }
            break;
          case Tasks.Vision.Core.RunningMode.LIVE_STREAM:
            taskApi.DetectAsync(image, GetCurrentTimestampMillisec(), imageProcessingOptions);
            break;
        }
      }
    }

    private void OnHandLandmarkDetectionOutput(HandLandmarkerResult result, Image image, long timestamp)
    {

      //This is when no hand found
      if(result.handLandmarks == null || result.handLandmarks.Count == 0)
      {
        lock(_palmlock)
        {
            _haspalmcenter = false;
            _hasLandmarks = false;
            _hasWorldLandmarks = false;
        }

        _handLandmarkerResultAnnotationController.DrawLater(result);
      return;
      }

      // Take the first hand and calulate the center point using the 4 knuckles and the wrist point
      var landmarks = result.handLandmarks[0].landmarks;

      float x = (landmarks[0].x + landmarks[5].x + landmarks[9].x + landmarks[13].x + landmarks[17].x) / 5f;

      float y = (landmarks[0].y + landmarks[5].y + landmarks[9].y + landmarks[13].y + landmarks[17].y) / 5f;

      float z = (landmarks[0].z + landmarks[5].z + landmarks[9].z + landmarks[13].z + landmarks[17].z) / 5f;

      //Save the data that it got and then take turn with the other scripts
      lock(_palmlock)
      {
        palmX = x;
        palmY = y;
        palmZ = z;

        _haspalmcenter = true;

        for (int i = 0; i < _landmarks.Length && i < landmarks.Count; i++)
        {
          _landmarks[i] = new Vector3(landmarks[i].x, landmarks[i].y, landmarks[i].z);
        }
        _hasLandmarks = true;

        if(result.handWorldLandmarks != null && result.handWorldLandmarks.Count >0)
        {
          var world = result.handWorldLandmarks[0].landmarks;
          for (int i = 0; i <21; i++)
            {
              _worldlandmarks[i] = new Vector3(world[i].x, world[i].y, world[i].z);
            }
            _hasWorldLandmarks = true;
        }
        else
          {
            _hasWorldLandmarks = false;
          }

          _isRightHand = result.handedness != null && result.handedness.Count > 0 && result.handedness[0].categories != null && result.handedness[0].categories.Count > 0 && result.handedness[0].categories[0].categoryName == "Right";
      }


      _handLandmarkerResultAnnotationController.DrawLater(result);
    }


  }
}
