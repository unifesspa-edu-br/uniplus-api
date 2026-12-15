namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Converters;

using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class IdentidadeDoItemDoEditalValueConverter : ValueConverter<IdentidadeDoItemDoEdital, string>
{
    public IdentidadeDoItemDoEditalValueConverter()
        : base(item => item.Chave, chave => IdentidadeDoItemDoEdital.DaChaveGravada(chave))
    {
    }
}
