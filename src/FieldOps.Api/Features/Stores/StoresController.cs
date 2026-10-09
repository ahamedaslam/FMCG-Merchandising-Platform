using FieldOps.Api.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FieldOps.Api.Features.Stores;

/// <summary>
/// Store master data: the retail outlets that field employees visit. Managers only.
/// Employees see a store's details through their own visits, not through this endpoint.
/// </summary>
[ApiController]
[Route("api/stores")]
[Authorize(Policy = Policies.ManagerOnly)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public class StoresController(StoreService stores) : ControllerBase
{
    /// <summary>Lists stores with search, filters and paging, ordered by name.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<StoreDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<PagedResult<StoreDto>> List([FromQuery] StoreListQuery query, CancellationToken ct) =>
        stores.ListAsync(query, ct);

    /// <summary>Gets one store.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<StoreDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<StoreDto> Get(int id, CancellationToken ct) => stores.GetAsync(id, ct);

    /// <summary>Creates an active store.</summary>
    /// <response code="201">Created. The Location header points at the new store.</response>
    /// <response code="400">Missing or invalid fields.</response>
    /// <response code="409">The same store (name, city and address, ignoring case) already exists.</response>
    [HttpPost]
    [ProducesResponseType<StoreDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<StoreDto>> Create(SaveStoreRequest request, CancellationToken ct)
    {
        var store = await stores.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = store.Id }, store);
    }

    /// <summary>Replaces a store's editable details. Active status is changed with activate/deactivate.</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType<StoreDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<StoreDto> Update(int id, SaveStoreRequest request, CancellationToken ct) =>
        stores.UpdateAsync(id, request, ct);

    /// <summary>Makes the store available for new visits again.</summary>
    [HttpPost("{id:int}/activate")]
    [ProducesResponseType<StoreDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<StoreDto> Activate(int id, CancellationToken ct) => stores.ActivateAsync(id, ct);

    /// <summary>
    /// Stops new visits being assigned to the store. Existing visits and history are kept;
    /// the response says how many open visits still need a decision.
    /// </summary>
    [HttpPost("{id:int}/deactivate")]
    [ProducesResponseType<DeactivateStoreResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<DeactivateStoreResponse> Deactivate(int id, CancellationToken ct) => stores.DeactivateAsync(id, ct);
}
