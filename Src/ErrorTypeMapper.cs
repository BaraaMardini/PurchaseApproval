public static class ErrorTypeMapper
{
    public static ErrorType GetErrorType(int code) =>
        Enum.IsDefined(typeof(ErrorType), code) ? (ErrorType)code : ErrorType.DatabaseError;
}
