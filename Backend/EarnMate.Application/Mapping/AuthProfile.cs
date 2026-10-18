using AutoMapper;
using EarnMate.Application.Models;
using EarnMate.Application.Models.DTO;
using EarnMate.Domain.Entities.Auth;
using EarnMate.Domain.Entities.Student;

namespace EarnMate.Application.Mapping;

public class AuthProfile : Profile
{
    public AuthProfile()
    {
        CreateMap<RegisterRequest, User>()
            .ForMember(user => user.Id, options => options.Ignore())
            .ForMember(user => user.RoleId, options => options.Ignore())
            .ForMember(user => user.Role, options => options.Ignore())
            .ForMember(user => user.PasswordHash, options => options.Ignore())
            .ForMember(user => user.LastLoginAt, options => options.Ignore())
            .ForMember(user => user.IsActive, options => options.MapFrom(_ => true))
            .ForMember(user => user.Locale, options => options.MapFrom(_ => "en"))
            .ForMember(user => user.CreatedAt, options => options.MapFrom(_ => DateTime.UtcNow))
            .ForMember(user => user.UpdatedAt, options => options.MapFrom(_ => DateTime.UtcNow));
        CreateMap<RegisterRequest, StudentProfile>()
            .ForMember(profile => profile.UserId, options => options.Ignore())
            .ForMember(profile => profile.FullName, options => options.MapFrom(request => request.FullName.Trim()));
        CreateMap<RegisterResult, AuthResponseData>();
        CreateMap<LoginResult, AuthResponseData>();
    }
}