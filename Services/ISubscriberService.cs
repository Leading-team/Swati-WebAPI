using SWWebAPI.Data;
using SWWebAPI.Handler;
using SWWebAPI.Models;
using System.Data;

namespace SWWebAPI.Services
{
    public interface ISubscriberService
    {
        Task<SubscriberResponseDto> CreateMagazineSubscriberAsync(ShippingAddressRequest request);
    }
}
