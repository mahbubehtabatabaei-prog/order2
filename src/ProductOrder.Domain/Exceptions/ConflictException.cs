using System;
using System.Collections.Generic;
using System.Text;
public class ConflictException : Exception
{
    public ConflictException(string message)
        : base(message)
    {
    }
}