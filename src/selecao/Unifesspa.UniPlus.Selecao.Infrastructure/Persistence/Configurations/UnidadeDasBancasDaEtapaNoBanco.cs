namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Domain.Entities;
using Domain.ValueObjects;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

/// <summary>
/// As quatro colunas da unidade que cuida das bancas da etapa. A declaração é opcional: a restrição da tabela só admite as quatro
/// preenchidas ou as quatro vazias.
/// </summary>
internal static class UnidadeDasBancasDaEtapaNoBanco
{
    internal static void MapearUnidadeDasBancas(this EntityTypeBuilder<EtapaProcesso> builder)
    {
        builder.OwnsOne(e => e.UnidadeDasBancas, unidade =>
        {
            unidade.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);
            unidade.Property(u => u.OrigemId).HasColumnName("unidade_das_bancas_origem_id").HasColumnType("uuid")
                .HasComment("Identificador da unidade que cuida das bancas da etapa, copiado ao salvar a etapa; ausente quando não declarada.");
            Texto(unidade.Property(u => u.Codigo), "codigo", LimitesDoEnvelope.UnidadeAdministradoraCodigo, "Código");
            Texto(unidade.Property(u => u.Sigla), "sigla", LimitesDoEnvelope.UnidadeAdministradoraSigla, "Sigla");
            Texto(unidade.Property(u => u.Nome), "nome", UnidadeAdministradoraSnapshot.NomeMaxLength, "Nome");
        });
        builder.Navigation(e => e.UnidadeDasBancas).IsRequired(false);
    }

    private static void Texto(PropertyBuilder<string> propriedade, string coluna, int tamanho, string rotulo) =>
        propriedade.HasColumnName($"unidade_das_bancas_{coluna}").HasColumnType($"character varying({tamanho})").HasMaxLength(tamanho).IsRequired()
            .HasComment($"{rotulo} da unidade que cuida das bancas da etapa: cópia do cadastro feita ao salvar a etapa; ausente quando não declarada.");
}
