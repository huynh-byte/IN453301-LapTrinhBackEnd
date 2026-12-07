using EduHub.Api.Data;
using EduHub.Api.Dtos;
using EduHub.Api.Mapping;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Api.Services;

public class MemberService : IMemberService
{
    private readonly AppDbContext _db;
    private readonly ILogger<MemberService> _log;

    public MemberService(AppDbContext db, ILogger<MemberService> log)
    {
        _db = db;
        _log = log;
    }

    public async Task<IReadOnlyList<MemberDto>> GetAllAsync(int page, int size)
        => await _db.Members
            .AsNoTracking()
            .OrderBy(m => m.FullName)
            .Skip((page - 1) * size).Take(size)
            .Select(m => new MemberDto(m.Id, m.FullName, m.Email))
            .ToListAsync();

    public async Task<MemberDto?> GetAsync(int id)
        => await _db.Members
            .AsNoTracking()
            .Where(m => m.Id == id)
            .Select(m => new MemberDto(m.Id, m.FullName, m.Email))
            .FirstOrDefaultAsync();

    // TODO(ch3c-T2): duplicate email -> LogWarning WITHOUT the email (it is personal data; it may appear in the HTTP
    //   response but never in the log). Success -> LogInformation("Created member {MemberId}", id): the id only, no name, no email.
    public async Task<ServiceResult<MemberDto>> CreateAsync(CreateMemberRequest request)
    {
        var entity = request.ToEntity();
        if (await _db.Members.AnyAsync(m => m.Email == entity.Email))
        {
            // The email is personal data: it goes in the HTTP response the caller asked for, never in the log.
            return ServiceResult<MemberDto>.Conflict($"Email '{entity.Email}' is already in use.");
        }

        _db.Members.Add(entity);
        await _db.SaveChangesAsync();
        return ServiceResult<MemberDto>.Ok(entity.ToDto());
    }
}
