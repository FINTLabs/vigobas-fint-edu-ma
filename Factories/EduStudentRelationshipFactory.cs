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
using FINT.Model.Resource;
using FINT.Model.Utdanning.Basisklasser;
using FINT.Model.Utdanning.Elev;
using HalClient.Net.Parser;
using Newtonsoft.Json;
using static VigoBAS.FINT.Edu.Constants;
using static VigoBAS.FINT.Edu.Utilities.Tools;

namespace VigoBAS.FINT.Edu
{
    class EduStudentRelationshipFactory
    {
        public static EduStudentRelationship Create
        (
            string systemIdUri,
            //string studentUri,
            //string schoolUri,
            //string category,
            string programmeareaUri,
            ElevforholdResource elevforholdResource
            //Dictionary<string, IEmbeddedResourceObject> programomradeMedlemskapDict

        )
        {
            var systemId = elevforholdResource.SystemId.Identifikatorverdi;
            var hovedskole = elevforholdResource.Hovedskole;

            string periodeStart = null;
            string periodeSlutt = null;
            if (elevforholdResource.Gyldighetsperiode !=null)
            {
                periodeStart = elevforholdResource.Gyldighetsperiode.Start.ToString(dateFormat);

                if (elevforholdResource.Gyldighetsperiode.Slutt != null)
                {
                    periodeSlutt = elevforholdResource.Gyldighetsperiode?.Slutt?.ToString(dateFormat);
                }                
            }

            string schoolUri = null;
            if (elevforholdResource.Links.TryGetValue(ResourceLink.school, out List<Link> schoolLinks))
            {
                schoolUri = LinkToString(schoolLinks);
            }

            string studentUri = null;
            if (elevforholdResource.Links.TryGetValue(ResourceLink.student, out List<Link> studentLinks))
            {
                studentUri = LinkToString(studentLinks);
            }

            string categoryUri = null;
            if (elevforholdResource.Links.TryGetValue(ResourceLink.studentCategory, out List<Link> studentCategoryLinks))
            {
                categoryUri = LinkToString(studentCategoryLinks);
            }

            return new EduStudentRelationship
            {
                ElevforholdSystemIdUri = systemIdUri,
                ElevforholdSystemId = systemId,
                ElevforholdHovedskole = hovedskole,
                ElevforholdGyldighetsperiodeStart = periodeStart,
                ElevforholdGyldighetsperiodeSlutt = periodeSlutt, 
                ElevforholdElevRef = studentUri,
                ElevforholdSkoleRef = schoolUri,
                ElevforholdElevkategori = categoryUri,
                ElevforholdProgramomrade = programmeareaUri
            };
        }
    
    
    }
}
