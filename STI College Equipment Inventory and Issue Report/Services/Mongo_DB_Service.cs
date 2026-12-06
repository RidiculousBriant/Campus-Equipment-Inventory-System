using System;
using System.Collections.Generic;
using System.Text;

using MongoDB.Driver;

namespace STI_College_Equipment_Inventory_and_Issue_Report.Services
{
    internal class Mongo_DB_Service_Connection
    {
        private readonly MongoClient client;
        private readonly IMongoDatabase database;

        public Mongo_DB_Service_Connection()
        {
            string connectionString = "mongodb://localhost:27017";
            client = new MongoClient(connectionString);
            database = client.GetDatabase("STI_College_Caloocan_Inventory_Management_System");
        }

        public async Task<bool> TestConnectionAsync()
        {
            try
            {
                await database.RunCommandAsync<MongoDB.Bson.BsonDocument>(
                    new MongoDB.Bson.BsonDocument("ping", 1)
                );

                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
                return false;
            }
        }
    }
}
