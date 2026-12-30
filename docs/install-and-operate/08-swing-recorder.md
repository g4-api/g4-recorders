# Module 8: The Swing recorder

[⬅ Back to overview](README.md) · [⬅ Module 7](07-verify-with-the-ping-routes.md)

⏱️ **About 8 minutes**

The Swing recorder records a Java Swing application on Windows, Linux or macOS. A small agent inside the application reports what you do, so the recorder sees the real controls and needs no screen hooks.

In this module, you will:

- Start the Swing recorder
- Choose the application to record
- Record a few steps and stop again
- Know what a recorded flow needs to replay

---

## Step 1: Start the recorder

1. Open the folder where you unpacked the Swing asset.
2. Start the program.

   - **On Windows:** double-click `G4.Recorders.Swing.exe`.
   - **On Linux and macOS:** run `dotnet G4.Recorders.Swing.dll` in a terminal.

3. Wait for the console window to show the G4 logo.

The recorder listens on `http://localhost:9959`. It needs no administrator rights and no Java of its own.

> **📝 Note:** Keep the `agent` folder next to the program. It holds the agent, and the small Java runtime that loads it into a running application.

---

## Step 2: Choose the application

The recorder records one application at a time. That is one Java process with all of its windows: dialogs, menus, file choosers, and windows that open later.

1. Start your Swing application.
2. Open a second terminal and list the running Java applications.

   ```bash
   curl http://localhost:9959/api/v4/g4/recorders/swing/recorder/applications
   ```

3. Note the `processId` of your application. The window titles help you find it, on Windows only. On Linux and macOS, look at `mainClass`.

> **💡 Tip:** Some applications have a launcher that starts the real program as a second Java process. Choose the process that shows the windows you want to record.

---

## Step 3: Start the recording

Run the command below with your process number.

```bash
curl -X POST http://localhost:9959/api/v4/g4/recorders/swing/recorder/application \
     -H "Content-Type: application/json" \
     -d '{"capabilities":{"alwaysMatch":{"swing:options":{"attach":{"processId":12345}}}}}'
```

The answer is the process of the recorded application.

The body is the one a G4 `SwingDriver` flow replays with. `swing:options` either attaches or starts:

| Option | Effect |
| --- | --- |
| `attach.processId` | Records the running application with this process |
| `attach.windowTitle` | Records the running application with this exact window title, on Windows only |
| `attach.mainClass` | Records the running application with this main class or jar |
| `app` | Starts this jar or program and records it |
| `arguments`, `javaPath`, `javaArguments`, `workingDirectory` | How to start it |

A client can start the recording over the hub instead. The hub method is `StartRecorder`, and it takes the same body.

> **⚠️ Pitfall:** Java 21 and later print a warning when an agent is loaded into a running application. The application works on as before. Starting the application with `app` avoids the warning.

---

## Step 4: Use the application

Click, type and choose as usual. Every step becomes one event. A text becomes an event when you leave the field. The [Swing events](../events/swing-events.md) page lists all of them.

The recorder never sends the text of a password field, also not when the field is inside a table cell.

---

## Step 5: Stop the recording

1. Run the command below. Use the process from Step 3.

   ```bash
   curl -X DELETE http://localhost:9959/api/v4/g4/recorders/swing/recorder/application/12345
   ```

2. Check that the answer is `true`.

An application that you started yourself goes on. An application that the recorder started with `app` ends.

---

## Step 6: Know what replay needs

A recorded flow replays through the [Swing Driver Server](https://github.com/g4-api/swing-driver-server), with the driver parameters you started the recording with:

```json
{
    "driver": "SwingDriver",
    "driverBinaries": "http://localhost:5557",
    "capabilities": {
        "alwaysMatch": {
            "swing:options": {
                "app": "C:\\orders\\orders.jar"
            }
        }
    },
    "firstMatch": [ {} ]
}
```

A process number changes with every start. For a flow you want to keep, use `app`, `attach.mainClass` or `attach.windowTitle`.

---

## ✔ Check your work

- [ ] The Swing recorder shows its console and listens on port 9959
- [ ] The list of applications holds yours
- [ ] You started a recording and got the process back
- [ ] You stopped the recording and the answer was `true`
- [ ] You know that replay needs the Swing Driver Server at `driverBinaries`

---

🎉 **You finished the path.** Something did not work? See the [troubleshooting page](troubleshooting.md).
