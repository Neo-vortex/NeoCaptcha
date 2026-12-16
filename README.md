
# NeoCaptcha - A Captcha Generation Library

## Overview

**NeoCaptcha** is a lightweight, efficient captcha generation library designed for use across multiple platforms. The library leverages SkiaSharp for rendering and provides a flexible solution for captcha creation in both .NET Core and ASP.NET Core environments.

NeoCaptcha generates captchas that can be used to validate user inputs, and includes noise elements like random lines to enhance the complexity of the captcha images.

## Features
- Multiplatform support via SkiaSharp.
- Customizable captcha text generation.
- Optional multi-color text for visual diversity.
- Simple API for integration with ASP.NET Core.
- Image format options (PNG/JPG), plus animated captchas (APNG).
- Text distortion, and noise curves that match the text.
- Optional proof of work with a configurable difficulty.

## Getting Started

To use NeoCaptcha in your project, you can follow the steps outlined for both the base usage and integration with ASP.NET Core.
```
dotnet add package NeoCaptcha 
```
```
dotnet add package NeoCaptcha.AspnetCore 
```
---

## 1. Base Usage (Non-ASP.NET Core)

### Installing the Package

1. Add **NeoCaptcha** to your project via NuGet or from the source.

### Captcha Class Usage

The core of the library is the `Captcha` class, which handles captcha creation. Below is how to generate a captcha image:

```csharp
using NeoCaptcha;

var captchaOptions = new CaptchaOptions
{
    CharacterCount = 6,
    Width = 220,
    Height = 70,
    ImageFormat = CaptchaImageFormat.PNG
};

var captcha = new Captcha(captchaOptions);

Console.WriteLine($"Captcha Text: {captcha.Text}");
Console.WriteLine($"Captcha Image Bytes Length: {captcha.ImageAsByteArray.Length}");
```

This code snippet generates a captcha image with random text, which is returned as a byte array that can be rendered in a UI.

---

## 2. ASP.NET Core Integration

You can easily integrate NeoCaptcha into your ASP.NET Core project by registering it as a service. This allows you to generate and validate captchas in your web API.

### Installing the Package

1. Add **NeoCaptcha** to your ASP.NET Core project via NuGet.

### Registering the Captcha Service

In the `Startup.cs` or `Program.cs` file, register NeoCaptcha as a service in the `ConfigureServices` method:

```csharp
public void ConfigureServices(IServiceCollection services)
{
    // 5 min expiration
    services.AddNeoCaptchaGenerator(TimeSpan.FromMinutes(5));
}
```

### Using the Captcha in a Controller

In your controller, you can now use the `ICaptchaGenerator` service to generate and validate captchas:

```csharp
using NeoCaptcha;
using Microsoft.AspNetCore.Mvc;

public class CaptchaController : ControllerBase
{
    private readonly ICaptchaGenerator _captchaGenerator;

    public CaptchaController(ICaptchaGenerator captchaGenerator)
    {
        _captchaGenerator = captchaGenerator;
    }

    [HttpGet]
    public async Task<IActionResult> GenerateCaptcha()
    {
        var captcha = await _captchaGenerator.GenerateNewCaptcha();
        Console.WriteLine(captcha.CaptchaId);
        return File(captcha.CaptchaImage, "image/png");
    }

   [HttpPost]
   [ServiceFilter(typeof(VerifyNeoCaptchaFilterFactory))]
   public async Task<IActionResult> VerifyCaptchaAttribFilterFactory( [FromBody] TestModel model)
   {
       return Ok("It works!");
   }

   [HttpPost]
   [VerifyNeoCaptcha]
   public async Task<IActionResult> VerifyCaptchaAttrib( [FromBody] TestModel model)
   {
       return Ok("It works!");
   }

   [HttpPost]
   public async Task<IActionResult> VerifyCaptchaManual([FromBody] TestModel model)
   {
       var result = await _captchaGenerator.ValidateCaptcha(model.CaptchaId, model.CaptchaChallenge);
       if (result == CaptchaValidationResult.OK)
       {
           return Ok("It works!");
       }
       return BadRequest("captcha error");
   }

   public class  TestModel : NeoCaptchaCapableModel
   {
       public required string Payload { get; set; }
   }
}
```

### Explanation:
- **GenerateCaptcha**: This endpoint generates a new captcha and returns the image as a PNG file.
- **VerifyCaptcha**: This endpoint verifies the user's input against the captcha.

---

## Proof of Work (optional)

Image text alone does not stop modern AI-based OCR. Proof of work makes the browser spend CPU time on every
attempt, which raises the cost of bulk automation. It does not prove that the client is human, so combine it
with rate limiting.

Enable it by passing a difficulty (0, the default, turns it off):

```csharp
services.AddNeoCaptchaGenerator(TimeSpan.FromMinutes(5), proofOfWorkDifficulty: 16);
```

1. Send the client `CaptchaId` and `ProofOfWorkDifficulty` along with the image. Never send `CaptchaResult`.
2. The client finds a `nonce` (at most 32 characters) for which `SHA-256("{captchaId}:{nonce}")` starts with at
   least that many zero bits. The captcha ID is in lowercase, hyphenated form.
3. The client submits it as `ProofOfWorkNonce`. `[VerifyNeoCaptcha]` checks it automatically. For manual
   validation, call `ValidateCaptcha(captchaId, challenge, nonce)`.

A missing or wrong nonce returns `PROOF_OF_WORK_FAILED` and uses up the captcha. Each extra bit doubles the average
work: 16 bits is about 65,000 hashes, 18 about 262,000. Test on slow phones before raising it.

To use a different difficulty for one captcha, for example on login or after failed attempts:

```csharp
var captcha = await _captchaGenerator.GenerateNewCaptcha(new CaptchaOptions(), proofOfWorkDifficulty: 18);
```

The example app has a ready-made Web Worker solver (`Examples/WebApplication1/wwwroot/neocaptcha-pow.js`) and a
demo page.

---

## CaptchaOptions Class

You can configure the captcha generation with the `CaptchaOptions` class:

```csharp
public class CaptchaOptions
{
    public int CharacterCount { get; set; } = 6;
    public int Width { get; set; } = 220;
    public int Height { get; set; } = 70;
    public CaptchaImageFormat ImageFormat { get; set; } = CaptchaImageFormat.PNG;
    public bool IsMultiColorText { get; set; } = false;
    public bool IsRandomRotation { get; set; } = false;
    public bool IsBackgroundNoiseEnabled { get; set; } = false;
    public bool IsBlurringEnabled { get; set; } = false;
    public bool UseRandomLineNoise { get; set; } = true;
    public bool IsTextDistortionEnabled { get; set; } = true;
    public bool IsContrastInversionEnabled { get; set; } = true;
    public bool IsStrokeCuttingEnabled { get; set; } = false;
    public float MotionContrast { get; set; } = 0.45f;
}
```

### Properties:
- **CharacterCount**: The number of characters in the captcha text.
- **Width**: The width of the captcha image.
- **Height**: The height of the captcha image.
- **ImageFormat**: The format of the generated image (PNG, JPG or APNG).
- **IsMultiColorText**: Blends several colors across the text. Weaker against OCR, because color separates the
  text from the gray background.
- **IsRandomRotation**: Rotates each character by up to 30 degrees.
- **IsBackgroundNoiseEnabled**: Adds random dots behind the text.
- **IsBlurringEnabled**: Softens the edges of the text and curves.
- **UseRandomLineNoise**: Draws curves in the same color as the text.
- **IsTextDistortionEnabled**: Warps and tilts the text and moves the characters close together.
- **IsContrastInversionEnabled**: Swaps dark and light inside random circles.
- **IsStrokeCuttingEnabled**: Erases thin curves through the text. Stops more OCR, but is also harder for people.
- **MotionContrast**: APNG only. How much darker the text is than the background, from 0 to 1.

Characters are drawn in a random mix of the common fonts installed on the server. Minimal Docker images often have
none, so install a few (for example `fonts-liberation` and `fonts-dejavu-core` on Debian).

### Animated captchas

```csharp
var options = new CaptchaOptions
{
    ImageFormat = CaptchaImageFormat.APNG,
    CharacterCount = 5,
    Width = 360,
    Height = 120
};
```

Text and background are both moving dots, so the text is clear in motion but hard to make out in a single frame.
Raise `MotionContrast` to make it easier to read, or lower it to make it harder for OCR. The result is an animated
PNG that plays in a normal `<img>` element; serve it as `image/png`. Use a larger size than for still images.

A solver written for this format can still recover the text by comparing frames. The flickering can also bother
people who are sensitive to motion, so always offer a still captcha as an alternative.

---

## Captcha Generation & Validation

- The **GenerateNewCaptcha** method returns a captcha image and its associated text.
- The **ValidateCaptcha** method checks if the user's input matches the captcha text.

---

## CaptchaManager Class

The `NeoCaptchaManager` is responsible for managing captcha instances, storing them temporarily, and validating user inputs:

```csharp
public class NeoCaptchaManager : ICaptchaGenerator
{
    private readonly FastCache<Guid, string> _captchaResultHolder = new ();

    public Task<CaptchaGeneratorResult> GenerateNewCaptcha(CaptchaOptions captchaOptions)
    {
        var captcha = new Captcha(captchaOptions);
        var id = Guid.NewGuid();
        var result = new CaptchaGeneratorResult(id, captcha.ImageAsByteArray);
        _captchaResultHolder.TryAdd(id, captcha.Text, expirationTime);
        return Task.FromResult(result);
    }

    public Task<CaptchaValidationResult> ValidateCaptcha(Guid captchaId, string challenge)
    {
        if (!_captchaResultHolder.TryRemove(captchaId, out var text))
        {
            return Task.FromResult(CaptchaValidationResult.EXPIRED);
        }

        return Task.FromResult(challenge == text ? CaptchaValidationResult.OK : CaptchaValidationResult.INVALID);
    }
}
```
## Using in Docker env :
Make sure you have "libfontconfig1" installed : 
```
RUN apt-get update \
&& apt-get install -y --no-install-recommends libfontconfig1 \
&& rm -rf /var/lib/apt/lists/*
```

## Captcha Outputs Example :
![image](https://github.com/user-attachments/assets/866f2bb3-7ba5-4de4-90f7-974e7c79f4d7)

### with multicolor
![image](https://github.com/user-attachments/assets/1ea0ec93-0325-48bc-80dc-080a492d91f6)

### with rotaion
![image](https://github.com/user-attachments/assets/8f1066a6-c063-4fce-9f43-d9e34978bdae)

### With Blur and Background Noise
![image](https://github.com/user-attachments/assets/58edfefd-943e-4eca-b9ca-f86b220afbfb)

---

AzCaptcha trying to solve captchas generated by NeoCaptcha (failing)
![image](https://github.com/user-attachments/assets/947f2128-1b5e-4a6d-9e44-5be5f009dd5d)



