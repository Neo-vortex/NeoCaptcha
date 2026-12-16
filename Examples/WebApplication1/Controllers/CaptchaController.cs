using Microsoft.AspNetCore.Mvc;
using NeoCaptcha.AspnetCore.Enums;
using NeoCaptcha;
using NeoCaptcha.AspnetCore;
using NeoCaptcha.AspnetCore.Attributes;
using NeoCaptcha.AspnetCore.Entities;
using NeoCaptcha.AspnetCore.Interfaces;

namespace WebApplication1.Controllers;

[ApiController]
[Route("[controller]/[action]")]
public class CaptchaController : ControllerBase
{
   private readonly ICaptchaGenerator _captchaGenerator;

   public CaptchaController(ICaptchaGenerator captchaGenerator)
   {
      _captchaGenerator = captchaGenerator;
   }


   [HttpGet]
   public async Task<IActionResult> GenerateCaptcha([FromQuery] bool animated = false)
   {
    var captcha = await  _captchaGenerator.GenerateNewCaptcha(new CaptchaOptions() with
    {
        CharacterCount = animated ? 5 : 6,
        Width = animated ? 360 : 220,
        Height = animated ? 120 : 70,
        ImageFormat = animated ? CaptchaImageFormat.APNG : CaptchaImageFormat.PNG
    });
    Response.Headers.Append("X-Captcha-Id", captcha.CaptchaId.ToString());
    Response.Headers.Append("X-Captcha-Difficulty", captcha.ProofOfWorkDifficulty.ToString());
    return File(captcha.CaptchaImage, "image/png");
   }


   [HttpPost]
   [VerifyNeoCaptcha]
   public async Task<IActionResult> VerifyCaptchaAttrib( [FromBody] TestModel model)
   {
       return Ok("It works!");
   }

   [HttpPost]
   [ServiceFilter(typeof(VerifyNeoCaptchaFilterFactory))]
   public async Task<IActionResult> VerifyCaptchaServiceFilter( [FromBody] TestModel model)
   {
       return Ok("It works!");
   }

   
   [HttpPost]
   public async Task<IActionResult> VerifyCaptchaManual([FromBody] TestModel model)
   {
       var result = await _captchaGenerator.ValidateCaptcha(model.CaptchaId, model.CaptchaChallenge, model.ProofOfWorkNonce);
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