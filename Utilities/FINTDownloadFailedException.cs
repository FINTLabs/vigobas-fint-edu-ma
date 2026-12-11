// VIGOBAS Identity Management System 
//  Copyright (C) 2022  Vigo IKS 
//  
//  Documentation - visit https://vigobas.vigoiks.no/ 
//  
//  This program is free software: you can redistribute it and/or modify 
//  it under the terms of the GNU Affero General Public License as 
//  published by the Free Software Foundation, either version 3 of the 
//  License, or (at your option) any later version. 
//  
//  This program is distributed in the hope that it will be useful, 
//  but WITHOUT ANY WARRANTY, without even the implied warranty of 
//  MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the 
//  GNU Affero General Public License for more details. 
//  
//  You should have received a copy of the GNU Affero General Public License 
//  along with this program.  If not, see https://www.gnu.org/licenses/.

using System;

namespace VigoBAS.FINT.Edu.Utilities
{
    class FINTDownloadFailedException : Exception
    {
        public FINTDownloadFailedException(string message)
       : base(message)
        {
        }
    }

    class FINTGetBearerTokenException : Exception
    {
        public FINTGetBearerTokenException(string message)
            : base(message)
        {
        }

        public FINTGetBearerTokenException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
