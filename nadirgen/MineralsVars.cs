namespace nadirgen;

public sealed partial class Minerals : IDisposable
{
    private int _maxImages;
    public int MaxImages {
        get { return _maxImages; }
        set {
            _maxImages = value;
            lock (_lock) {
                using var sqlCommand = _sqlConnection.CreateCommand();
                sqlCommand.Connection = _sqlConnection;
                sqlCommand.CommandText =
                    $"UPDATE {TableVars} SET {AttributeMaxImages} = @{AttributeMaxImages}";
                sqlCommand.Parameters.AddWithValue($"@{AttributeMaxImages}", _maxImages);
                sqlCommand.ExecuteNonQuery();
            }
        }
    }
}
