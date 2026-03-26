# InputPilot

[简体中文](./README.zh-CN.md)

An AI-powered desktop input enhancement tool that provides more natural assistance for everyday writing and coding workflows.

InputPilot **does not replace your existing input method**. Instead, it works as a lightweight enhancement layer on top of your current input flow and provides the following capabilities in common desktop applications:

- Text completion
- Code completion
- Text correction
- Text translation

## Overview

Traditional input methods are good at character input, but they are usually limited when it comes to improving expression after the text has already been entered.  
InputPilot focuses on the stage after input, helping users continue writing, revise text, correct mistakes, and translate content more efficiently within their existing workflow. It is suitable for scenarios such as academic writing, technical documentation, office work, coding, and cross-language content processing.

## Feature Demos

### 1. Text Completion

Continue writing based on the current context so that the output stays natural, coherent, and aligned with the original text. Once enabled, it is triggered automatically after a short idle period by default, and you can press `Tab` to accept the suggestion.

<img src="./assets/gifs/text-completion.gif" alt="Text Completion Demo" width="900" />

### 2. Code Completion

Complete function implementations based on existing drafts, surrounding context, and comments. This is useful for drafting code, expanding comments, and filling in boilerplate logic.

<img src="./assets/gifs/code-completion.gif" alt="Code Completion Demo" width="900" />

### 3. Text Correction

Correct and polish selected text by fixing typos, awkward phrasing, and inconsistent wording while preserving the original meaning as much as possible. Once enabled, it is triggered with `F2` by default, and `Tab` applies the replacement. If multiple correction positions are available, you can switch between them with the `` ` `` key (the key below `Esc` and to the left of `1`).

<img src="./assets/gifs/text-correction.gif" alt="Text Correction Demo" width="900" />

### 4. Text Translation

Translate selected text directly inside the desktop workflow, reducing the need to switch back and forth between different tools. Once enabled, it is triggered with `F4` by default, and `Tab` applies the replacement.

<img src="./assets/gifs/text-translation.gif" alt="Text Translation Demo" width="900" />

## Key Features

- **Does not replace the input method**: keeps your existing typing habits and enhances the workflow on top of current applications
- **Supports both natural language and code scenarios**: useful for writing paragraphs, completing functions, and expanding comments
- **Selection-based processing**: correction and translation are centered around selected text for more direct interaction
- **Multiple LLM configurations**: completion, correction, and translation can each use different providers, credentials, models, and parameters
- **Floating overlay UI**: integrates into the desktop workflow in a lightweight way
- **Application whitelist support**: features can be restricted to specific applications only

## Settings UI

### Main Settings Window

<img src="./assets/screenshots/settings-main.png" alt="InputPilot Settings Window" width="900" />

### Key Management Window

<img src="./assets/screenshots/key-manager.png" alt="InputPilot Key Management Window" width="900" />

> Note: the screenshots above do not include the Prompt settings for each feature. Those are explained separately below.

## Settings Reference

### 1. General Settings

- **Settings File**: the path of the current configuration file
- **Enabled**: global switch; when turned off, all features are disabled
- **Run at Startup**: whether the application starts automatically with the system
- **Language**: UI language of the settings window

### 2. Application Whitelist

- **Enable Completion Whitelist**: allow completion only in whitelisted applications
- **Enable Correction Whitelist**: allow correction only in whitelisted applications
- **Enable Translation Whitelist**: allow translation only in whitelisted applications
- **Manage Whitelist**: open the whitelist management window and maintain the list of allowed applications

### 3. Floating Overlay

Used to control where suggestions appear and how the overlay looks.

- **Mode**: overlay positioning mode  
  - `FollowCaret`: show near the current caret position  
  - `Fixed`: show at a fixed position on the desktop
- **Fallback to Fixed**: automatically fall back to fixed mode when the caret position cannot be detected correctly
- **Fixed Position Left / Top**: display coordinates when fixed mode is used
- **Fixed Size W / H**: whether to use a fixed width and height; when disabled, the overlay can resize automatically based on content
- **Offset X / Y**: offset relative to the caret in `FollowCaret` mode
- **Max Size W / H**: maximum allowed size of the overlay to prevent it from taking over too much screen space
- **Font**: font size in the overlay
- **Corner Radius**: corner radius of the overlay
- **Opacity**: background opacity of the overlay

### 4. Completion Basics

Used to control when automatic completion is triggered and how the generated text is inserted back into the target application.

- **Enable Completion**: whether automatic completion is enabled
- **Idle Threshold (ms)**: how long the user must stop typing before a completion request is triggered; if it triggers too often, increase this value; `1000` means `1` second
- **Max Context Characters**: maximum amount of context sent to the model; longer context usually improves accuracy, but consumes more tokens
- **Min Trigger Characters**: minimum number of typed characters before completion is allowed; useful for preventing overly frequent triggers on very short input
- **Paste Delay (ms)**: waiting time when using clipboard-based insertion, to avoid continuing before the clipboard has been restored
- **Accept**: key used to accept the current completion
- **Cancel**: key used to dismiss the current suggestion
- **Insert Mode**: how generated text is written back to the target application  
  Common modes include `Auto`, `Unicode`, `UnicodeLines`, and `Clipboard`  
  - `Unicode` / `UnicodeLines`: closer to character-by-character or line-based injection  
  - `Clipboard`: paste the whole content at once, which is often more stable  
  - `Auto`: let the application choose based on built-in rules
- **Restore**: whether to restore the original clipboard content after clipboard-based insertion  
  Full restore may introduce lag in some environments; restarting the app usually resolves it. If stability matters more, restoring text only is often a better choice.

### 5. Correction Basics

Used to control how manual correction is triggered.

- **Enable Manual Correction**: whether correction on selected text is enabled
- **Prefer App-level Hotkey Handling**: let this application handle the correction hotkey first, reducing the chance that the target application intercepts it
- **Trigger**: shortcut key used to start correction
- **Cycle**: key used to switch between multiple correction candidates or positions

### 6. Translation Basics

Used to control translation for selected text.

- **Enable Translation**: whether translation is enabled
- **Prefer App-level Hotkey Handling**: let this application handle the translation hotkey first
- **Trigger**: shortcut key used to start translation
- **Target Language**: target language for translation output

### 7. Provider and Credential Management

- **Manage Providers**: manage available model provider definitions
- **Manage Keys**: manage API keys or environment variable bindings

Common fields in this area mean:

- **Provider**: model provider configuration, such as base URL, request path, and default model
- **Credential**: authentication information used when calling the API
- **Model**: the specific model currently selected
- **Temperature**: sampling temperature; lower values are usually more stable, while higher values tend to be more diverse
- **Max Tokens**: maximum output length for a single generation  
  If completion often stops mid-sentence, or correction/translation only returns half of the expected output, this value is one of the first things to check
- **Timeout (ms)**: request timeout for the API call

### 8. Per-feature LLM Settings

Completion, correction, and translation can each be configured with different model settings, typically including:

- **Provider**
- **Credential**
- **Model**
- **Temperature**
- **Max Tokens**
- **Timeout (ms)**
- **Prompt**

The prompt is used to constrain the model's behavior. For example:

- **Completion**: output only the continuation, without repeating the original text
- **Correction**: output only the corrected text, without explanations
- **Translation**: output only the translated result, without additional commentary

If you want different features to use different models, such as a faster model for completion, a more stable one for correction, and a cheaper one for translation, you can configure them separately.

### 9. Bottom Buttons

- **Reload**: reload settings from the configuration file
- **Save**: save current changes

## Configuration Guide

### 1. Configure a Provider

First, open **Manage Providers**.

If the provider you want is not included in the built-in list, then it must support an **OpenAI-compatible API**, meaning it can be called through an OpenAI-compatible chat completions interface. In most cases, you need at least the following information:

- Base URL
- Chat Completions Path
- Default model name

As long as the service supports the OpenAI-compatible protocol, it can usually be integrated into InputPilot.

### 2. Configure a Key

Next, open **Manage Keys**.

You can bind credentials to a provider in one of the following common ways:

- directly enter an **API Key**
- reference a locally configured **environment variable**

If you want a key to be used only for a specific provider, you can bind it to that provider. If you want it to act as a general-purpose credential, you can leave it unbound.

### 3. Choose the Actual Model in LLM Settings

Return to the main settings page, then configure **Completion LLM / Correction LLM / Translation LLM** separately by selecting:

- Provider
- Credential
- Model
- Temperature
- Max Tokens
- Timeout
- Prompt

Suggested configuration ideas:

- **Completion**: prioritize speed; `Temperature` can be slightly higher
- **Correction**: prioritize stability; `Temperature` is usually better set lower
- **Translation**: prioritize accuracy and brevity; `Temperature` is also usually better kept low

### 4. Enable the Features

After the model configuration is complete, enable the features you need:

- global switch **Enabled**
- **Enable Completion**
- **Enable Manual Correction**
- **Enable Translation**

If you are using application whitelists, also make sure the target application has been added to the corresponding whitelist.

### 5. Save and Start Using It

Click **Save** to apply the configuration. After that, in supported desktop applications:

- stop typing for a short time to trigger completion
- select text and press the correction hotkey to trigger correction
- select text and press the translation hotkey to trigger translation

## Tech Stack

- C#
- .NET
- WPF
- Win32 / UI Automation
- LLM API integration

## Current Status

This project is still under active development.

The current public version mainly demonstrates the following core capabilities:

- context-aware text completion
- code-oriented completion
- correction based on selected text
- translation based on selected text
- floating overlay interaction and multi-model configuration

## Known Limitations

- Not all applications currently allow reliable detection of editable text regions
- The current version works mainly in browsers, Word, txt editors, and some IDEs
- Different applications behave differently with text injection methods, so you may need to switch the insert mode for better stability
- Some computers may have issues with crashing or unexpected shutdowns

## Getting Started

### Option 1: Download a Release

You can download the latest packaged build from:

[Latest Release](../../releases/latest)

### Option 2: Build from Source

```bash
git clone https://github.com/Terakomari-Gandesblood/InputPilot.git
cd InputPilot