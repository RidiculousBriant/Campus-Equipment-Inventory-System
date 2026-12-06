using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

using MongoDB.Driver;
using STI_College_Equipment_Inventory_and_Issue_Report.Models;

namespace STI_College_Equipment_Inventory_and_Issue_Report.Services
{
    internal class Activity_Log_Service
    {
        private readonly IMongoCollection<Activity_Log> logs;

        public Activity_Log_Service()
        {
            var client = new MongoClient("mongodb://localhost:27017");

            var database = client.GetDatabase(
                "STI_College_Caloocan_Inventory_Management_System"
            );

            logs = database.GetCollection<Activity_Log>("ActivityLogs");
        }

        // Create a new activity log
        public async Task AddLogAsync(Activity_Log log)
        {
            await logs.InsertOneAsync(log);
        }

        // Retrieve all activity logs
        public async Task<List<Activity_Log>> GetAllLogsAsync()
        {
            return await logs
                .Find(Builders<Activity_Log>.Filter.Empty)
                .SortByDescending(log => log.DateCreated)
                .ToListAsync();
        }
    }
}
