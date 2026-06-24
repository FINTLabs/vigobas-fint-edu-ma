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
using System.Collections.Generic;
using FINT.Model.Felles.Kompleksedatatyper;
using FINT.Model.Resource;
using FINT.Model.Utdanning.Utdanningsprogram;
using FINT.Model.Utdanning.Elev;
using HalClient.Net.Parser;
using Newtonsoft.Json;
using static VigoBAS.FINT.Edu.Constants;

namespace VigoBAS.FINT.Edu
{
    class ElevforholdFactory
    {
        public static Elevforhold Create(IEmbeddedResourceObject elevforholdData)
        {
            var systemId = new Identifikator();
            var gyldighetsperiode = new Periode();
            bool hovedskole = false;

            var values = elevforholdData.State;

            if (values.TryGetValue(FintAttribute.systemId, out IStateValue systemIdValue))
            {
                systemId =
                    JsonConvert.DeserializeObject<Identifikator>(systemIdValue.Value);
            }
            else
            {
                systemId = null;
            }
            if (values.TryGetValue(FintAttribute.gyldighetsperiode, out IStateValue periodeValue))
            {
                gyldighetsperiode = JsonConvert.DeserializeObject<Periode>(periodeValue.Value);
            }
            else
            {
                gyldighetsperiode = null;
            }
            if (values.TryGetValue(FintAttribute.hovedskole, out IStateValue hovedskoleValue))
            {
                hovedskole = Convert.ToBoolean(hovedskoleValue.Value);
            }
            return new Elevforhold
            {
                SystemId = systemId,
                Gyldighetsperiode = gyldighetsperiode,
                Hovedskole = hovedskole
            };            
        }
    }
}
