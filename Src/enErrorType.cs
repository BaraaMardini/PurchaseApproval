public enum ErrorType
{
    None = 0,
    InvalidId = 1,
    NotFound = 2,
    BadRequest = 3,
    Conflict = 4,
    DatabaseError = 5,
    Unauthorized = 6,     // NEW
    Forbidden = 7,        // NEW
    InvalidState = 8,     // NEW
    ValidationError = 9   // NEW
}
