using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SWWebAPI.Data;
using SWWebAPI.Handler;
using SWWebAPI.Models;
using System.Data;

namespace SWWebAPI.Services
{
    public class SubscriberService : ISubscriberService
    {
        private readonly ApplicationDbContext _dbContext;

        public SubscriberService(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<SubscriberResponseDto> CreateMagazineSubscriberAsync(ShippingAddressRequest request)
        {
            int SubscriberId = 0;
            bool IsExistingSubscriber = false;
            var connection = _dbContext.Database.GetDbConnection();

            await using var command = connection.CreateCommand();

            command.CommandText = "dbo.CreateNewSubscriber";
            command.CommandType = CommandType.StoredProcedure;

            command.Parameters.Add(new SqlParameter("@FullName", request.FullName));
            if(!string.IsNullOrEmpty(request.Password))
            {
                var encryptedPassword = PasswordHashHandler.HashPassword(request.Password);
                command.Parameters.Add(new SqlParameter("@Password", encryptedPassword));
            }
            command.Parameters.Add(new SqlParameter("@Email", (object?)request.Email ?? DBNull.Value));
            command.Parameters.Add(new SqlParameter("@Mobile", request.Phone));
            command.Parameters.Add(new SqlParameter("@Address", request.Address));
            command.Parameters.Add(new SqlParameter("@City", request.City));
            command.Parameters.Add(new SqlParameter("@State", request.State));
            command.Parameters.Add(new SqlParameter("@PostalCode", request.PostalCode));
            command.Parameters.Add(new SqlParameter("@CountryId", request.CountryId));

            var subscriberIdParam = new SqlParameter("@SubscriberId", SqlDbType.Int)
            {
                Direction = ParameterDirection.Output
            };
            command.Parameters.Add(subscriberIdParam);

            var subscriberExistsParam = new SqlParameter("@IsExisting", SqlDbType.Bit)
            {
                Direction = ParameterDirection.Output
            };
            command.Parameters.Add(subscriberExistsParam);

            bool openedConnection = connection.State != ConnectionState.Open;

            try
            {
                if (openedConnection)
                    await connection.OpenAsync();

                await command.ExecuteNonQueryAsync();

                SubscriberId = (int)subscriberIdParam.Value;
                IsExistingSubscriber = (bool)subscriberExistsParam.Value;

                return new SubscriberResponseDto
                {
                    SubscriberId = SubscriberId,
                    IsExisting = IsExistingSubscriber
                };
            }
            catch (SqlException ex)
            {
                throw new Exception("Failed to create subscriber", ex);
            }
            finally
            {
                if (openedConnection)
                    await connection.CloseAsync();
            }
        }
    }
}
