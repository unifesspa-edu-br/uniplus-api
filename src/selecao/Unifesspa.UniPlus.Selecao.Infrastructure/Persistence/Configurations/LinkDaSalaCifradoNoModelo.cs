namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Como o link de uma sala fica no banco: os bytes já cifrados, na coluna informada.</summary>
internal static class LinkDaSalaCifradoNoModelo
{
    internal static PropertyBuilder<LinkDaSalaCifrado?> GuardaOLinkCifrado(this PropertyBuilder<LinkDaSalaCifrado?> propriedade, string coluna) =>
        propriedade.HasColumnName(coluna).HasColumnType("bytea")
            .HasConversion(link => link!.ParaBytes(), bytes => LinkDaSalaCifrado.Reidratar(bytes))
            .ClassificaComo(ClassificacaoDeProtecao.Sensivel);
}
