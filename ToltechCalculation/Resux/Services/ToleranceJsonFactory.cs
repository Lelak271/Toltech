using Toltech.App.ToltechCalculation.Resux.DTO;

namespace Toltech.App.ToltechCalculation.Resux
{
    class ToleranceJsonFactory
    {
        public static ToleranceTripletJson MakeTriplet(
          bool useDatabaseOri, int idOri, string nameOri, string commentOri, double valOri,
          bool useDatabaseInt, int idInt, string nameInt, string commentInt, double valInt,
          bool useDatabaseExtr, int idExtr, string nameExtr, string commentExtr, double valExtr,
          double inflX, double inflY, double inflZ, double infl) => new()
          {
              InflX = inflX,
              InflY = inflY,
              InflZ = inflZ,
              Infl = infl,
              Origin = MakeDef(useDatabaseOri, idOri, nameOri, commentOri, valOri),
              Intermediate = MakeDef(useDatabaseInt, idInt, nameInt, commentInt, valInt),
              Extremity = MakeDef(useDatabaseExtr, idExtr, nameExtr, commentExtr, valExtr)

          };

        public static ToleranceDefinitionJson MakeDef(
            bool useDatabase, int id, string name, string comment, double value) => new()
            {
                Id = id.ToString(),
                IsDb = useDatabase,

                Name = name,
                Comment = comment,
                Value = value,
                //InflX = inflX,
                //InflY = inflY,
                //InflZ = inflZ,
                //Infl = infl,
            };

    }
}
