const channel = new BroadcastChannel("hisweety_website_instance");

let isDuplicate = false;
// --- Debug logging ---
    function logDebug(msg, critical) {
      const box = document.getElementById("debugLog");
      const div = document.createElement("div");
      div.className = "log-entry" + ((critical) ? " critical" : "");
	  if (critical) {
		  const [firstLine, ...rest] = msg.split(/\r?\n/);
		  const remaining = rest.join('\n');
		  div.innerHTML = `<span class="time">[${new Date().toLocaleTimeString()}]</span> <span class="fline">Exception: ${firstLine}</span> ${remaining}`;
	  }
	  else {
		div.innerHTML = `<span class="time">[${new Date().toLocaleTimeString()}]</span> ${msg}`;	  
	  }
      box.appendChild(div);
      box.scrollTop = box.scrollHeight;
    }

    // --- Collapsible HTTP entry builder ---
    // direction: "out" (→) or "in" (←)
    // meta: { method, statusCode, time }
    // details: { headers, body, raw, ... }  (any object; rendered as sections)
    function buildHttpRow(direction, url, meta, details) {
      const row = document.createElement("div");
      row.className = "http-row";

      const summary = document.createElement("div");
      summary.className = "http-summary";

      const arrowBtn = document.createElement("button");
      arrowBtn.className = "http-arrow-btn";
      arrowBtn.type = "button";
      arrowBtn.title = "Expand details";
      arrowBtn.textContent = direction === "out" ? "→" : "←";

      const badge = document.createElement("span");
      if (direction === "out") {
        badge.className = "http-method";
        badge.textContent = meta.method || "GET";
      } else {
        badge.className = "http-status" + ((meta.statusCode || 0) >= 400 ? " err" : "");
        badge.textContent = meta.statusCode != null ? String(meta.statusCode) : "---";
      }

      const urlEl = document.createElement("span");
      urlEl.className = "http-url";
      urlEl.textContent = url;
      urlEl.title = url;

      const timeEl = document.createElement("span");
      timeEl.className = "http-time";
      timeEl.textContent = meta.time || new Date().toLocaleTimeString();

      summary.appendChild(arrowBtn);
      summary.appendChild(badge);
      summary.appendChild(urlEl);
      summary.appendChild(timeEl);

      const detailsEl = document.createElement("div");
      detailsEl.className = "http-details";

      // Render details object as sections
      if (details && typeof details === "object") {
        const keys = Object.keys(details);
        keys.forEach((key) => {
          const sec = document.createElement("div");
          sec.className = "section-title";
          sec.textContent = key.replace(/_/g, " ").toUpperCase();       

          const valEl = document.createElement("div");
          const val = details[key];
		  if (val !== null)
		  {
			  detailsEl.appendChild(sec);
			  if (typeof val === "string") {
				valEl.textContent = val;
			  } else {
				try {
				  valEl.textContent = JSON.stringify(val, null, 2);
				} catch {
				  valEl.textContent = String(val);
				}
			  }
			  detailsEl.appendChild(valEl);
		  }
        });
      } else if (details != null) {
        detailsEl.textContent = String(details);
      }

      arrowBtn.addEventListener("click", () => {
        const open = detailsEl.classList.toggle("open");
        arrowBtn.classList.toggle("expanded", open);
      });

      row.appendChild(summary);
      row.appendChild(detailsEl);
      return row;
    }

    // --- Public API to push entries from backend/WebSocket ---
    window.pushOutgoingRequest = function(method, url, details) {
      const box = document.getElementById("outgoingLog");
      // clear idle placeholder if present
      if (box.children.length === 1 && box.firstElementChild.textContent.includes("Waiting")) {
        box.innerHTML = "";
      }
      const row = buildHttpRow("out", url, { method, time: new Date().toLocaleTimeString() }, details);
      box.appendChild(row);
      box.scrollTop = box.scrollHeight;
    };

    window.pushIncomingResponse = function(statusCode, url, details) {
      const box = document.getElementById("incomingLog");
      if (box.children.length === 1 && box.firstElementChild.textContent.includes("Waiting")) {
        box.innerHTML = "";
      }
      const row = buildHttpRow("in", url, { statusCode, time: new Date().toLocaleTimeString() }, details);
      box.appendChild(row);
      box.scrollTop = box.scrollHeight;
    };
	
// Fetch Request Logs
function ParseNewLogs(json) {
	for (let i = 0; i < json.length; i++) { // Outgoing logs
		if (json[i][0] == 1) {
			window.pushOutgoingRequest(
			  json[i][1][0],
			  json[i][1][1],
			  {
				headers: json[i][1][2],
				body: (json[i][1][3].length > 0) ? (json[i][1][3]) : (null),
				raw: json[i][1][4]
			  }
			);
		}
		else if (json[i][0] == 2) { // Incoming logs
			window.pushIncomingResponse(
			  json[i][1][0],
			  json[i][1][1],
			  {
				headers: json[i][1][2],
				body: (json[i][1][3].length > 0) ? (json[i][1][3]) : (null),
				raw: json[i][1][4]
			  }
			);
		}
		else if (json[i][0] == 3) { // Custom Rom added v2
			ParseCustomRomDetails(json[i]);
		}
		else if (json[i][0] == 4) { // device details
			let theSame = JSON.stringify(_baseDevice) === JSON.stringify(json[i][1]);
			if (!theSame) {
				_baseDevice = json[i][1];
				ParseConfigurationDialog();
				SaveConfiguration();
			}
		}
		else if (json[i][0] == 5) { // Regex length
			if (json[i][1] == 0 && regexSwitch.checked) {
				if (document.querySelector("#regexScripts").value.length > 0) {
					SetRegexScript(true);
				}
			}
			else if (json[i][1] > 0 && !regexSwitch.checked) {
				SetRegexScript(true);
			}
		}
		else if (json[i][0] == 6 && json[i].length > 1) { // Exception length
			for (let a = 0, b = json[i][1].length; a < b; a++) {
				logDebug(json[i][1][a], true);
			}		
		}
	}
}

let customRom_IsSystem = 0, _targetOs = [], _baseDevice = [];

let setupSetter = null;

function SetCustomRomData(system) {
	if (setupSetter != null) {
		clearTimeout(setupSetter);
	}
	
	if (customRom_IsSystem == 0) {
		_targetOs = [];
		_baseDevice = [];
	}
	
	/// COMPLETE
	setupSetter = setTimeout(function() {	
		let sendData = [];
		
		if (masterSwitch.checked) {		
			let pkgsInputs = document.querySelectorAll(".pkg-row input");
		
			sendData = [
				pkgsInputs[0].value, // Device Model
				pkgsInputs[1].value, // Vendor - Region
				pkgsInputs[2].value, // Base
				pkgsInputs[3].value, // Cust
				pkgsInputs[4].value, // Preload
				customRom_IsSystem, // Update Method
				document.querySelector('input[name="targetType"]:checked').value, // Update Type
				document.querySelector('input[name="interceptType"]:checked').value // Intercept Type
			];
			
			if (sendData[0].length > 0 && sendData[1].split(' - ').length > 1 &&
				sendData[2].length > 0 && sendData[3].length > 0 && sendData[4].length > 0) {
					
				SendFetchRequest("SETCUSTOMROM", JSON.stringify(sendData), "application/json");					
			}
		}
		else {
			SendFetchRequest("SETCUSTOMROM", JSON.stringify(sendData), "application/json");
		}
		
	}, system ? 1 : 1000);
}

function ParseCustomRomDetails(json) {
	if (json[1] == 0) {
		if (masterSwitch.checked) {
			SetCustomRomData(true);
		}
	}		
	else if (json[1] == 1) {
		let pkgsInputs = document.querySelectorAll(".pkg-row input");
		pkgsInputs[0].value = json[2][0]; // Device Model
		pkgsInputs[1].value = json[2][1] + " - " + json[2][2]; // Vendor & Region
		pkgsInputs[2].value = json[2][3]; // Base
		pkgsInputs[3].value = json[2][5]; // Cust
		pkgsInputs[4].value = json[2][4]; // Preload
		
		let targetBase = json[2][6], targetCust = json[2][8], targetPrelaod = json[2][7];
		
		_targetOs = [targetBase, targetCust, targetPrelaod];
		
		let intercept = json[2][11], osType = json[2][10], requestMethod = json[2][9];
		
		customRom_IsSystem = requestMethod;
		// intercept
		document.querySelector(`input[name="interceptType"][value="${intercept}"]`).checked = true;
		// target
		document.querySelector(`input[name="targetType"][value="${osType}"]`).checked = true;
		
		if (!masterSwitch.checked) {
			masterSwitch.checked = true;
			masterSwitch.dispatchEvent(new Event('change', { bubbles: true }));
		}
		else {
			SaveConfiguration();
		}
	}
}

/*window.pushIncomingResponse(
  302,
  "https://query.hicloud.com/redirect",
  {
    headers: {
      "Location": "https://update.dbankcdn.com/file.zip"
    },
    body: "",
    raw: "HTTP/1.1 302 Found\r\nLocation: https://update.dbankcdn.com/file.zip\r\n..."
  }
);*/

function SendFetchRequest(endpoint, body = null, content_type = "application/json") {
	if (body == null) {
		return fetch("http://127.0.0.1:6969/" + endpoint, {
		  "headers": {
			"accept": "*/*",
			"accept-language": "en-GB,en-US;q=0.9,en;q=0.8,fa;q=0.7,ru;q=0.6"
		  },
		  "method": "GET",
		});
	}
	else {
		return fetch("http://127.0.0.1:6969/" + endpoint, {
		  "headers": {
			"accept": "*/*",
			"accept-language": "en-GB,en-US;q=0.9,en;q=0.8,fa;q=0.7,ru;q=0.6",
			"content-type": content_type
		  },
		  "method": "POST",
		  "body": body
		});
	}
}

let logsInterval = setInterval(function() {
	if (isDuplicate)
		return;
	
	SendFetchRequest("LOGS").then(resp => resp.json()).then(response => {
		ParseNewLogs(response);
	});
}, 800);

function clearLogs() {
	const box = document.getElementById("outgoingLog");
	box.innerHTML = '<div class="log-entry"><span class="time">[idle]</span> Waiting for outgoing requests...</div>';
	
	const incoming = document.getElementById("incomingLog");
	incoming.innerHTML = '<div class="log-entry"><span class="time">[idle]</span> Waiting for incoming responses...</div>';
	
	_baseDevice = [];
	
	ParseConfigurationDialog();
	SaveConfiguration();
	
	document.getElementById("debugLog").innerHTML = '<div class="log-entry"><span class="time">[info]</span> Web panel initialized.</div>';
	logDebug("Logs cleared", false);
}

async function ExitProgram() {
	try {
         await SendFetchRequest("EXIT");
		 clearInterval(logsInterval);
		 document.body.innerHTML = "<div style='margin: 10px; border-left: 3px solid red; padding: 0px 1px 3px 6px;'>Application closed successfully.<div>";        
    } catch (error) {
		 clearInterval(logsInterval);		
		 document.body.innerHTML = "<div style='margin: 10px; border-left: 3px solid red; padding: 0px 1px 3px 6px;'>Application closed successfully.<div>";       
    }
}

// file loader
function loadFile() {
    return new Promise((resolve, reject) => {
        const input = document.createElement('input');
        input.type = 'file';
        input.accept = '.txt,.json';

        input.onchange = (event) => {
            const file = event.target.files[0];
            if (!file) {
                reject(new Error('No file selected'));
                return;
            }

            const reader = new FileReader();
            reader.onload = (e) => resolve({
                content: e.target.result,
                file: file
            });
            reader.onerror = () => reject(reader.error);
            reader.readAsText(file);
        };

        input.click();
    });
}

async function saveJsonWithDialog(jsonData, suggestedName = 'regex.json') {
  // 1. Check if the browser supports it
  if (!window.showSaveFilePicker) {
	ShowAlert("Error", "Current browser does not support the native save dialog, please use Chrome or Edge.", "Close", null);
    return;
  }

  try {
    // 2. Pop up the system save dialog
    const fileHandle = await window.showSaveFilePicker({
      suggestedName: suggestedName,
      types: [{
        description: 'JSON Files',
        accept: { 'application/json': ['.json'] },
      }],
    });

    // 3. Create a writable stream and write the content
    const writable = await fileHandle.createWritable();
	if (typeof jsonData === "object") {
		await writable.write(JSON.stringify(jsonData, null, 2));
	}
	else {
		await writable.write(jsonData);	
	}
    await writable.close();
  } catch (err) {
    // User cancelled the dialog or an error occurred
    if (err.name !== 'AbortError') {
      console.error('Save failed:', err);
    }
  }
}

function loadRegexScripts() {
	loadFile().then(resp => {		
		try {
			let jsonInput = JSON.parse(resp.content);
			const regexTextArea = document.querySelector("#regexScripts");
			regexTextArea.value = JSON.stringify(jsonInput, null, 2);
			logDebug("Regex Scripts loaded", false);
			regexTextArea.className = "";
			
			SaveConfiguration();
			SetRegexScript(true);
		} catch (e) {			
			ShowAlert("Error", "Regex script json is invalid. Do you want to load the script?", "Close", "Load").then(choice => {
				if (choice == 2) {
					const regexTextArea = document.querySelector("#regexScripts");
					regexTextArea.value = resp.content;
					regexTextArea.className = "";			
					logDebug("Regex Scripts loaded", false);
					SaveConfiguration();
					SetRegexScript(true);			
				}
			});
		}
	});
}


function saveRegexScripts() {
  const raw = document.getElementById("regexScripts").value;
  if (raw.length == 0)
	  return;
  
  try {
	saveJsonWithDialog(JSON.parse(raw));
	
	logDebug("Regex scripts saved.", false);
  } catch (e) {	
	ShowAlert("Error", "Regex script json is invalid. Do you want to save the script?", "Close", "Save").then(choice => {
		if (choice == 2) {
			saveJsonWithDialog(raw);
		}
		else {
			logDebug("Invalid JSON in regex scripts: " + e.message, true);		
		}
	});
  }
}


let regexTimer = null;

function SetRegexScript(instant) {
	let regexInput = document.getElementById("regexScripts");
	
	if (regexTimer != null) {
		clearTimeout(regexTimer);
		regexTimer = null;
		instant = false;
	}
	
	regexTimer = setTimeout(function() {
		let sendData = "";
		if (regexSwitch.checked) {
			sendData = regexInput.value;
		}
		
		SendFetchRequest("SETREGEX", sendData, "text/html").then(resp => resp.json()).then(response => {
			if (response.stats == 200) {			
				regexInput.className = (regexSwitch.checked && sendData.length > 0) ? "success" : "";
			}
			else {
				regexInput.className = "error";			
			}
		});
		
		regexTimer = null;
	}, instant ? 1 : 500);
}

// Helper dialog
function IsDownGradeorJump(target, warner) {
	if (_baseDevice.length == 4) {
		let myBase = parseInt(_baseDevice[2].split('.')[0]);
		let tagetBase = parseInt(target.split('.')[0]);
		
		if (isNaN(myBase) || isNaN(tagetBase))
			return false;
		
		if (myBase > tagetBase) {
			warner.innerText = "Downgrading to a lower firmware can be risky and might potentially brick.";
			
			if ((myBase - 1) > tagetBase) {
				warner.style.color = "";		
			}
			else {
				warner.style.color = "#f3af09";
			}
		}
		else if ((myBase + 1) < tagetBase) {
			warner.innerText = "Upgrading the device by jumping a major version (version " + (myBase + 1) + ") might brick the device.";
			warner.style.color = "";
		}		
		return false;
	}
	else {
		return false;
	}
}

function InstallationDetailsGenerate() {
	let inputs = Array.from(document.querySelectorAll("span.val"), el => el.innerText.replace("\n", "").trim());
	let warner = document.querySelector("div.warn");
	
	if (inputs[0].length == 0 && inputs[1].length == 0 && inputs[2].length == 0) {
		warner.innerText = "Installation notes will be listed here to prevent bricking the device while using HiSweet Proxy.";
		warner.style.color = "#abce00";
		return;
	}
	
	if (inputs[3].length == 0 && inputs[4].length == 0) {
		warner.innerText = "Installation notes will be listed here to prevent bricking the device while using HiSweet Proxy.";
		warner.style.color = "#abce00";
		return;
	}
	
	if (inputs[0].length > 0 && inputs[3].length > 0 && inputs[0] != inputs[3]) {
		warner.innerText = "Installing other models' firmware might brick your device!";
		warner.style.color = "";	
		return;
	}
	
	if (inputs[1].length > 0 && inputs[4].length > 0 && inputs[1] != inputs[4]) {
		warner.innerText = "Installing other regions' firmware might brick your device!";
		warner.style.color = "";	
		return;
	}
	
	/*if (inputs[2] != "Yes") {
		warner.innerText = "Your device is not certified, you need to use authentication bridge for install to succeed.";
		warner.style.color = "#f3af09";
		return;
	}*/
	
	if (inputs[0].length > 0 && inputs[1].length > 0 && /*inputs[2].length > 0 &&*/ inputs[3].length > 0 && inputs[4].length > 0) {
		if (!IsDownGradeorJump(inputs[5], warner)) {
			warner.innerText = "You're all set and ready to install the firmware.";
			warner.style.color = "#38f309";
		}
		return;
	}
	
	warner.innerText = "Installation notes will be listed here to prevent bricking the device while using HiSweet Proxy.";
	warner.style.color = "#abce00";
}

function ParseConfigurationDialog() {
	if (masterSwitch.checked) {
		let notes = document.querySelectorAll("span.val");
		let packagesList = document.querySelectorAll(".pkg-row input");
		
		for (let i = 0; i < notes.length; i++) {
			let displayDetails = false;
			if (i == 0) {
				if (_baseDevice.length == 3) {
					notes[i].innerHTML = _baseDevice[0] + "<br>";
					displayDetails = true;
				}
			}
			else if (i == 1) {
				if (_baseDevice.length == 3) {
					notes[i].innerHTML = _baseDevice[1] + "<br>";
					displayDetails = true;
				}
			}
			else if (i == 2) {
				/*if (_baseDevice.length == 3) {
					notes[i].innerHTML = (_baseDevice[2] ? "Yes" : "No") + "<br>";		
					displayDetails = true;
				}*/
			}
			else if (i == 3) {
				if (packagesList[0].value.length > 0 && packagesList[0].value.includes('-')) 
				{
					notes[i].innerHTML = packagesList[0].value + "<br>";				
					displayDetails = true;
				}			
			}
			else if (i == 4) {			
				if (packagesList[1].value.length > 0 && packagesList[1].value.includes(' - ')) 
				{
					notes[i].innerHTML = packagesList[1].value + "<br>";				
					displayDetails = true;
				}			
			}
			else if (i == 5) {
				if (_targetOs.length > 0) {
					notes[i].innerHTML = _targetOs[0] + "<br>" + _targetOs[1] + "<br>" + _targetOs[2] + "<br>";
					displayDetails = true;			
				}
				else {
					if (packagesList[2].value.length > 0 && 
						packagesList[3].value.length > 0 && 
						packagesList[4].value.length > 0) 
					{
						notes[i].innerHTML = packagesList[2].value + "<br>" + packagesList[3].value + "<br>" + packagesList[4].value + "<br>";
						
						displayDetails = true;
					}
				}	
			}
			
			if (displayDetails) {
				notes[i].previousElementSibling.style.visibility = "visible";
			}
			else {
				notes[i].previousElementSibling.style.visibility = "visible";	
				notes[i].innerHTML = "<br>";				
			}		
		}
		
		InstallationDetailsGenerate();	
	}
	else {
		let spanValues = document.querySelectorAll("span.val");
		for (let i = 0; i < spanValues.length; i++) {
			let spanItem = spanValues[i];
			spanItem.previousElementSibling.style.display = "inline-block";
			spanItem.previousElementSibling.style.visibility = "hidden";
			if (i == (spanValues.length - 1)) {
				spanItem.innerHTML = "<br><br><br>";			
			}
			else {
				spanItem.innerHTML = "<br>";			
			}
		};
		
		//Installing other model variants might be risky and can brick your phone.
		document.querySelector("div.warn").innerText = "Installation notes will be listed here to prevent bricking the device while using HiSweet Proxy.";
		document.querySelector("div.warn").style.color = "#abce00";
	}
}

// Layout Configuration
let masterSwitch = document.querySelector("#masterSwitch");
let regexSwitch = document.querySelector("#regexSwitch");


let configuration_Initialized = false;
function LoadConfiguration() {
	let settings = localStorage.getItem("settings");
	
	if (settings != null) {
		settings = JSON.parse(settings);
	}
	
	if (settings == null || !('baseDevice' in settings)) {
		settings = {
			switches: [false, false],
			packages: ["", "", "", "", "", 0],
			regex: "",
			radios: [0, 0],
			targetOS: [],
			baseDevice: []
		};
		
		localStorage.setItem("settings", JSON.stringify(settings));
	}
	else {
	}
	
	// Switches state
	masterSwitch.checked = settings.switches[0];
	regexSwitch.checked = settings.switches[1];
	
	// Packages
	let packagesNames = document.querySelectorAll(".pkg-row input");
	for (let i = 0; i < 5; i++) {
		packagesNames[i].value = settings.packages[i];
	}
	customRom_IsSystem = settings.packages[5];
	// targetOS
	_targetOs = settings.targetOS;
	// base device
	_baseDevice = settings.baseDevice;
	// Regex
	document.querySelector("textarea#regexScripts").value = settings.regex;
	
	// Radios
	let radios = document.querySelector(`input[name="interceptType"][value="${settings.radios[0]}"]`);
	radios.checked = true; 
	
	radios = document.querySelector(`input[name="targetType"][value="${settings.radios[1]}"]`);
	radios.checked = true; 
	
	//	
	configuration_Initialized = true;
	
	ParseConfigurationDialog();
	SetRegexScript(true);
}

function SaveConfiguration() {	
	if (!configuration_Initialized)
		return;
	
	let settings = JSON.parse(localStorage.getItem("settings"));
	
	// switches
	settings.switches = [
		masterSwitch.checked,
		regexSwitch.checked
	];
	
	// Packages
	let packagesNames = document.querySelectorAll(".pkg-row input");
	for (let i = 0; i < 5; i++) {
		settings.packages[i] = packagesNames[i].value;
	}
	
	settings.packages[5] = customRom_IsSystem;
	
	// Target	
	settings.targetOS = _targetOs;
	// Base Device
	settings.baseDevice = _baseDevice;
	//Regex
	let regexJson = document.querySelector("textarea#regexScripts");
	settings.regex = regexJson.value;
	
	//Radios
	let radiosJson = document.querySelectorAll('input[type="radio"]:checked');
	settings.radios = [radiosJson[0].value, radiosJson[1].value];
	
	localStorage.setItem("settings", JSON.stringify(settings));
	
	ParseConfigurationDialog();
}

LoadConfiguration();

// Master Switches
function masterSwitchChanged(switcher, system) {
	if (switcher.id == "masterSwitch") {
		var inputs = document.querySelectorAll('.pkg-row input');
		for (var i = 0; i < inputs.length; i++) {
		  inputs[i].disabled = !switcher.checked;
		  inputs[i].style.opacity = switcher.checked ? '1' : '0.4';
		}
		
		inputs = document.querySelectorAll('div.radios input');
		for (var i = 0; i < inputs.length; i++) {
			inputs[i].disabled = !switcher.checked;
			let opacity = switcher.checked ? '1' : '0.4';
			
			if (inputs[i].parentNode.parentNode.style.opacity !== opacity) {
				inputs[i].parentNode.parentNode.style.opacity = opacity;
			}
		}
			
		document.querySelector("button.clibpard").style.opacity = switcher.checked ? '1' : '0.4';
		document.querySelector("button.clibpard").disabled = !switcher.checked;
		
		if (!system && !masterSwitch.checked) {
			SetCustomRomData(false);
		}
	}
	else if (switcher.id == "regexSwitch") {
		var textArea = document.querySelector('#regexScripts');
		textArea.disabled = !switcher.checked;
		textArea.style.opacity = switcher.checked ? '1' : '0.4';
		
		textArea.className = "";
		
		SetRegexScript(true);
	}
	
	switcher.nextElementSibling.style.backgroundColor = switcher.checked ? '#4da6ff' : '#2e3440';
	switcher.nextElementSibling.firstElementChild.style.transform = switcher.checked ? 'translateX(22px)' : 'translateX(0px)';
	
	if (!system) {
		SaveConfiguration();
	}
}

masterSwitch.addEventListener("change", function() { masterSwitchChanged(masterSwitch, false); });
masterSwitchChanged(masterSwitch, true);

regexSwitch.addEventListener("change", function() { masterSwitchChanged(regexSwitch, false); });
masterSwitchChanged(regexSwitch, true);


document.querySelectorAll(".pkg-row input").forEach(input => {
	input.addEventListener("input", function() {
		customRom_IsSystem = 0;
		SetCustomRomData(false);
		SaveConfiguration();
	});
});

document.querySelectorAll('input[type="radio"]').forEach(input => {
	input.addEventListener("change", function() {
		if (this.checked) {
			SetCustomRomData(false);			
			SaveConfiguration();
		}
	});
});

document.querySelector("textarea#regexScripts").addEventListener("input", RegexInput);

function RegexInput() {
	SetRegexScript(false);
	SaveConfiguration();
}

let premiseResolver;
// Alert system
const alert = new Audio("alert.mp3");
async function ShowAlert(title, info, button1Text, button2Text, success = false) {
	
	if (success) {
		document.querySelector(".message-icon.success").style.display = "flex";
		document.querySelector(".message-icon:not(.success)").style.display = "none";
	}
	else {
		alert.play();
		document.querySelector(".message-icon.success").style.display = "none";
		document.querySelector(".message-icon:not(.success)").style.display = "";
	}
	
	document.querySelector(".message-overlay").style.display = "flex";
	
	
	document.querySelector(".message-dialog .message-title").innerText = title;
	document.querySelector(".message-dialog .message-text").innerText = info;
	
	
	document.querySelector(".message-dialog .message-button").innerText = button1Text;
	
	if (button2Text != null) {
		let confirmer = document.querySelector(".message-dialog .message-button-confirm");
		confirmer.innerText = button2Text;
		confirmer.style.display = "inline-block";
	}	
	else {
		let confirmer = document.querySelector(".message-dialog .message-button-confirm");
		confirmer.style.display = "none";		
	}

	return new Promise(resolve => {
		premiseResolver = resolve;
    });
}

function ConfirmMessageBox() {
	if (premiseResolver != null) {
		premiseResolver(2);
		premiseResolver = null;
	}
	
	CloseMessageBox();
}

function CloseMessageBox() {
	document.querySelector(".message-overlay").style.opacity = 0;
	
	setTimeout(function() {
		document.querySelector(".message-overlay").style.display = "none";
		document.querySelector(".message-overlay").style.opacity = 1;
		
		if (premiseResolver != null) {
			premiseResolver(1);
			premiseResolver = null;
		}
	}, 200);
}

function clearRegexScripts() {
	ShowAlert("Confirm", "Clear Regex Script?", "Close", "Clear").then(choice => {
		if (choice == 2) {
			const regexTextARea = document.getElementById("regexScripts");
			regexTextARea.value = "";
			regexTextARea.className = "";		
			logDebug("Regex scripts cleared.", false);
			SaveConfiguration();
			SetRegexScript(true);	
		}
	});
}


function SetUpApplication() {
	SetPillStatus("Starting HiSuite Patch...  ", 30);
	SendFetchRequest("SETUP").then(resp => resp.json()).then(response => {
		if (response.message == "Success") {
			SetPillStatus("Patching: httpcomponent.dll", 30);
			
			ShowAlert("Info", "HiSuite Successfully Patched!", "Close", null, true);
		}
		else {
			let showMessage = "HiSuite version is not supported.";
			if (response.message == "AccessDenied") {
				showMessage = "Access to HiSuite files was denied. (close app if running)";
			}
			else if (response.message == "HiSuiteNotInstalled") {
				showMessage = "HiSuite is not installed, install hisuite first.";
			}
			else if (response.message == "HiSuiteCorrupted") {
				showMessage = "HiSuite files are corrupted, reinstall hisuite.";
			}
			else if (response.message == "HiSuiteCorrupted") {
				showMessage = "Patching HiSuite has failed.";
			}
			ShowAlert("Error", showMessage, "Close", null);
			
		}
		
		SetPillStatus("HiSweet is running...", 100);			
	});	
}

function SetUpApplicationHonor() {
	SetPillStatus("Starting HonorSuite Patch...  ", 30);
	SendFetchRequest("SETUPHONOR").then(resp => resp.json()).then(response => {
		if (response.message == "Success") {
			SetPillStatus("Patching: httpcomponent.dll", 30);
			
			ShowAlert("Info", "HonorSuite Successfully Patched!", "Close", null, true);
		}
		else {
			let showMessage = "HonorSuite version is not supported.";
			if (response.message == "AccessDenied") {
				showMessage = "Access to HonorSuite files was denied. (close app if running)";
			}
			else if (response.message == "HiSuiteNotInstalled") {
				showMessage = "HonorSuite is not installed, install honorsuite first.";
			}
			else if (response.message == "HiSuiteCorrupted") {
				showMessage = "HonorSuite files are corrupted, reinstall honorsuite.";
			}
			else if (response.message == "HiSuiteCorrupted") {
				showMessage = "Patching HonorSuite has failed.";
			}
			ShowAlert("Error", showMessage, "Close", null);
			
		}	
		SetPillStatus("HiSweet is running...", 100);			
	});	
}


function SetPillStatus(text, percent) {
	let statsPill = document.querySelector(".status-pill");
	statsPill.innerText = text;
	statsPill.style.backgroundSize = percent + "% 100%";
}

function openGithub() {
	window.open("https://github.com/professorJTJ/HiSweet-Proxy", "_blank");
}

function openDocuments() {
	window.open("https://github.com/ProfessorJTJ/HiSweet-Proxy/wiki", "_blank");	
}

/***** Clibpard handler ******/
function InvalidFirmwareClipboard() {
	ShowAlert("Invalid Firmware", "Correct firmware example:\r\nNAM-L29-LGRP2 102.0.1.249(C432E2R1P2)", "Close", null);
	return false;
}

function ParseFirmwareData(input) {
	const match = input.match(/\(C(\d+)E(\d+)R(\d+)P(\d+)\)/);
	if (match) {
		return match.slice(1).map(String);
	}
	else {
		return false;
	}
}

function IsFirmChinese(base) {
	const match = base.match(/\d+/);
	let number = match ? Number(match[0]) : false;
	if (number === false)
		return true;
	
	if ((number % 2) == 0)
		return false;
	
	return true;
}

const vendorMapper = {"10":"hw-ru","16":"mtn-za","25":"claro-la","27":"artist-cn","33":"altice-all","34":"optus-au","40":"tef-normal","45":"tigo-la","55":"ti-it","69":"telcel-mx","77":"hw-la","89":"demo-eea","93":"channel-th","94":"hw-tr","106":"ice-cr","109":"orange-all","111":"softbank-jp","130":"etcstore-th","185":"hw-meafnaf","212":"iusacell-mx","301":"channel-id","316":"vodacom-za","318":"hw-spcseas","346":"vha-au","431":"hw-eea","432":"hw-eu","451":"telstra-au","461":"hw-cea","521":"telefonica-la","555":"h3g-it","578":"hw-ca","605":"hw-la","635":"hw-jp","636":"hw-spcseas","652":"demo-eu","675":"hw-in","700":"all-cn","719":"kddiuq-jp","721":"porsche-normal","735":"demo-cn","771":"hw-la","781":"hw-eu","782":"hw-eu","786":"porsche-cn","790":"demo-cmcc","792":"telus-ca-C792","800":"softbankcorp-jp","828":"porsche-ru","865":"allyyqx-cn","866":"alljddz-cn","900":"hw-normal","937":"allcpdz-cn","992":"rakutenmno-jp","00":"all-cn","01":"cmcc-cn","02":"vodafone-es"};

function RegionCodeToVendor(code) {
	if (code in vendorMapper) {
		return vendorMapper[code];
	}
	
	return "";
}

document.querySelector("button.clibpard").addEventListener("click", function() {
	SendFetchRequest("GETCLIPBOARD").then(resp => resp.text()).then(response => {
		//NAM-L29-LGRP2 102.0.1.249(C432E2R1P2)
		//LYN-AN00-LGRP7 8.0.0.182(C00E45R102P5)
		let romDetails = [];
		
		if (!response.includes("(C") || !response.includes("-LGRP"))
			return InvalidFirmwareClipboard();
		
		
		response = response.split(" ");
		if (response.length < 2)
			return InvalidFirmwareClipboard();
		
		let model = response[0].split('-'); //NAM-L29-LGRP2
		if (model.length != 3)
			return InvalidFirmwareClipboard();
			
		let firmwareData = ParseFirmwareData(response[1]);
		if (firmwareData === false)
			return InvalidFirmwareClipboard();			
		
		let baseBuild = response[1].substr(0, response[1].indexOf('('));
		
		if (baseBuild.split('.').length != 4) // 102.0.1.249
			return InvalidFirmwareClipboard();
		
		romDetails.push(model[0] + "-" + model[1]);
		romDetails.push("C" + firmwareData[0] + " - " + RegionCodeToVendor(firmwareData[0]));
		
		romDetails.push(model[0] + "-" + model[2] + "-" + (IsFirmChinese(model[2]) ? "CHN " : "OVS ") + baseBuild);
		
		baseBuild = baseBuild.split('.');
		let halfBuild = baseBuild[0] + "." + baseBuild[1] + "." + baseBuild[2] + ".";
		
		// CUST
		romDetails.push(model[0] + "-" + model[1] + "-CUST " + halfBuild + firmwareData[1] + "(C" + firmwareData[0] + ")");
		
		// Preload
		romDetails.push(model[0] + "-" + model[1] + "-CUST " + halfBuild + firmwareData[3] + "(C" + firmwareData[0] + "R" + firmwareData[2] + ")");
		
		let pkgInputs = document.querySelectorAll(".pkg-row input");
		pkgInputs[0].value = romDetails[0];
		pkgInputs[1].value = romDetails[1];
		pkgInputs[2].value = romDetails[2];
		pkgInputs[3].value = romDetails[3];
		pkgInputs[4].value = romDetails[4];
		
		SaveConfiguration();
	});
});

channel.postMessage("CHECK_INSTANCE");
channel.onmessage = (event) => {
    if (event.data === "CHECK_INSTANCE") {
        channel.postMessage("INSTANCE_EXISTS");
    }

    if (event.data === "INSTANCE_EXISTS") {
        isDuplicate = true;
        
		ShowAlert("Error", "Another instance of the panel is opened. Run only one instance at a time.", "Close", null);
    }
};