namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
/// <summary>
/// As colunas que dizem por que modalidade uma pessoa concorre ou foi classificada num cálculo registrado. A modalidade revela raça, renda ou
/// deficiência: fica em claro, com a proteção de dado sensível, para o banco poder filtrar e ordenar por ela.
/// </summary>
internal static class ColunaDaModalidadeDaPessoa
{
    internal static void MapearModalidadeDaPessoa(this PropertyBuilder<string> coluna, string comentario) =>
        coluna.HasMaxLength(PreenchimentoDasVagas.CodigoDaModalidadeMaxLength).IsRequired()
            .ClassificaComo(ClassificacaoDeProtecao.Sensivel).HasComment(comentario);

    internal static void MapearModalidadesDaPessoa(this PrimitiveCollectionBuilder<IReadOnlyList<string>> coluna, string comentario) =>
        coluna.ElementType(static codigo => codigo.HasMaxLength(PreenchimentoDasVagas.CodigoDaModalidadeMaxLength)).IsRequired()
            .UsePropertyAccessMode(PropertyAccessMode.Field).ClassificaComo(ClassificacaoDeProtecao.Sensivel).HasComment(comentario);
}
