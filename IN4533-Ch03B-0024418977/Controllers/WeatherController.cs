using EduHub.Api.Weather;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class WeatherController(WeatherClient client) : ControllerBase
{
    // TODO(ch3b-T4): call client.GetCurrentAsync(lat, lon, ct) and return Ok(weather.Current), and turn failures into
    //   Problem Details (Problem(title: ..., detail: ..., statusCode: ...)) in this order:
    //     catch (TimeoutRejectedException)   -> 504  (Polly.Timeout: too slow even after the retries)
    //     catch (BrokenCircuitException)     -> 503  (Polly.CircuitBreaker: the circuit is open, nothing was sent)
    //     catch (HttpRequestException)       -> 502  (4xx, 5xx, no connection)
    //     catch (System.Text.Json.JsonException) -> 502  (unreadable body)
    //   A null result is also 502. Add [ProducesResponseType] for 200, 502, 503 and 504.
    /// <summary>Current weather (default: Cao Lãnh). Calls the external weather API through the resilient typed client.</summary>
    [HttpGet]
    public Task<IActionResult> Get(double lat = 10.46, double lon = 105.63, CancellationToken ct = default)
    {
        _ = client;   // remove this line when you implement the action
        throw new NotImplementedException("TODO(ch3b-T4)");
    }
}
