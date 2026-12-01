# BSL pose recognition

`BslGestureRecognizer` reads Quest hand joints through Unity XR Hands, learns labelled static poses, and raises `OnRecognitionJson` with the group JSON contract:

```json
{"label":"HELLO","confidence":0.94,"status":"recognised"}
```

If the pose is unknown, tracking is lost, or classes are too close, it sends `label: "UNKNOWN"` and `status: "unrecognised"`. Confidence is a nearest-template similarity score, not a calibrated probability.

## Sample collection

1. Open `SampleScene` in the repository's Unity `6000.6.8f1` editor and run it on Quest 3 with hand tracking enabled. The scene loads `BSLInterface` additively, so the recognition display appears with the XR scene.
2. Keep the component's hand choice on the signing hand (Right by default).
3. In the in-headset **Train a Sign** panel, enter an agreed label, hold the pose, and tap **Capture Sample**. Repeat several times for each label and include natural pose variations.
4. The samples are stored on that headset at `Application.persistentDataPath/bsl-pose-templates.json`.
5. `BSLInterfaceController` subscribes to the active recognizer and displays its JSON result. The message shape is `{"label":"HELLO","confidence":0.94,"status":"recognised"}`.

Templates are device-local. To pre-seed a team library, export/copy the JSON as a Unity `TextAsset` and assign it to `Initial Template Json`; samples saved on a device take precedence over that asset.

## Scope and tuning

This baseline recognises static hand shapes. It cannot recognise signs whose meaning depends on movement or facial expression. `Max Pose Distance`, `Minimum Class Gap`, and `Minimum Confidence` should be tuned from Quest recordings of the group's agreed signs. The current repository did not contain labelled training examples, so none are fabricated here.

The component is attached to `[BuildingBlock] Camera Rig` in `SampleScene`. OpenXR's `Hand Tracking Subsystem` feature is enabled for Android and Standalone so XR Hands can provide the joint data.
