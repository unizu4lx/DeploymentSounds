using System;
using System.Linq.Expressions;
using System.Reflection;

namespace DeploymentSounds
{
    internal static class Compatibility
    {
        private static FieldInfo FindField(PartModule module, string name)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public |
                BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            for (Type type = module.GetType(); type != null && type != typeof(PartModule); type = type.BaseType)
            {
                FieldInfo field = type.GetField(name, flags);
                if (field != null) return field;
            }
            return null;
        }

        public static string ReadClipField(PartModule module, string name)
        {
            FieldInfo field = FindField(module, name);
            if (field?.FieldType == typeof(string)) return field.GetValue(module) as string;
            Log.WarnOnce(module.moduleName + "." + name, "Animation field unavailable: " + module.moduleName + "." + name);
            return null;
        }

        public static Func<bool> BindMotion(PartModule module, Rule rule)
        {
            if (string.IsNullOrEmpty(rule?.MotionField)) return null;
            FieldInfo field = FindField(module, rule.MotionField);
            if (field == null || !field.FieldType.IsEnum ||
                !Enum.IsDefined(field.FieldType, rule.OpeningValue) || !Enum.IsDefined(field.FieldType, rule.ClosingValue))
            {
                Log.WarnOnce(module.moduleName + ":motion", "Unsupported motion state field on " +
                    module.moduleName + ": " + rule.MotionField);
                return null;
            }

            try
            {
                var value = Expression.Field(Expression.Constant(module, field.DeclaringType), field);
                var opening = Expression.Constant(Enum.Parse(field.FieldType, rule.OpeningValue), field.FieldType);
                var closing = Expression.Constant(Enum.Parse(field.FieldType, rule.ClosingValue), field.FieldType);
                var read = Expression.Lambda<Func<bool>>(Expression.OrElse(
                    Expression.Equal(value, opening), Expression.Equal(value, closing))).Compile();
                read(); // Verify that this runtime can access the field before it enters the polling loop.
                return read;
            }
            catch (Exception ex) when (ex is NotSupportedException || ex is MemberAccessException || ex is ArgumentException)
            {
                Log.WarnOnce(module.moduleName + ":motion-bind", "Cannot bind motion state on " + module.moduleName + ": " + ex.Message);
                return null;
            }
        }
    }
}
