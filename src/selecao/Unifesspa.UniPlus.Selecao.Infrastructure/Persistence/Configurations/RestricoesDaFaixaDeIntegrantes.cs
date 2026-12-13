namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

internal static class RestricoesDaFaixaDeIntegrantes
{
    internal static void Configurar<T>(EntityTypeBuilder<T> builder, string tabela) where T : class =>
        builder.ToTable(tabela, configuracao =>
        {
            configuracao.HasCheckConstraint($"ck_{tabela}_composicao_de_integrantes",
                "regra_deliberacao_modo IS NULL OR ((regra_deliberacao_integrantes IS NOT NULL AND minimo_de_integrantes IS NULL AND maximo_de_integrantes IS NULL) OR (regra_deliberacao_integrantes IS NULL AND minimo_de_integrantes IS NOT NULL AND maximo_de_integrantes IS NOT NULL))");
            configuracao.HasCheckConstraint($"ck_{tabela}_limites_de_integrantes",
                "regra_deliberacao_modo IS NULL OR minimo_de_integrantes IS NULL OR (minimo_de_integrantes >= 1 AND maximo_de_integrantes >= minimo_de_integrantes)");
            configuracao.HasCheckConstraint($"ck_{tabela}_faixa_sem_votacao",
                $"regra_deliberacao_modo IS NULL OR minimo_de_integrantes IS NULL OR (regra_deliberacao_modo = '{ModoDeDeliberacao.AtoIndividual.Codigo()}' AND regra_deliberacao_quorum IS NULL AND regra_deliberacao_criterio IS NULL AND regra_deliberacao_desempate IS NULL AND regra_deliberacao_encerramento IS NULL AND regra_deliberacao_sem_unanimidade IS NULL)");
        });
}
