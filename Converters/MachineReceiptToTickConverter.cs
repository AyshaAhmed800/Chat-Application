using System;
using System.Globalization;
using Avalonia.Data.Converters;
using ChatApplication.Common;
using ChatApplication.Controllers;
namespace ChatApplication.Converters
{

    public class MachineReceiptToTickConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            if (value is MachineReceipt receipt && parameter is string param)
            {
                if (param == "Single" && receipt >= MachineReceipt.SingleTick)
                    return true;
                if (param == "Double" && receipt >= MachineReceipt.DoubleTick)
                    return true;
                if (param == "Blue" && receipt >= MachineReceipt.BlueTick)
                    return true;
            }
            return false;
        }
        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}