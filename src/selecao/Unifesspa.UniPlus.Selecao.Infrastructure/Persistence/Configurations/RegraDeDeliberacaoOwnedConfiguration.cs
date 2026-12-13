namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Forma das colunas da <see cref="RegraDeDeliberacao"/> embutida na banca da fase e na banca da
/// etapa, num lugar só: as duas bancas guardam a mesma regra e não podem divergir na tabela.
/// </summary>
internal static class RegraDeDeliberacaoOwnedConfiguration
{
    public static OwnedNavigationBuilder<TDono, RegraDeDeliberacao> ConfigurarRegraDeDeliberacao<TDono>(
        this OwnedNavigationBuilder<TDono, RegraDeDeliberacao> regra)
        where TDono : class
    {
        ArgumentNullException.ThrowIfNull(regra);

        regra.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);

        regra.Property(r => r.Modo).HasColumnName("regra_deliberacao_modo").IsRequired().HasComment("Modo de deliberação da banca.");
        regra.Property(r => r.Integrantes).HasColumnName("regra_deliberacao_integrantes").HasComment("Quantidade de integrantes da banca.");
        regra.Property(r => r.TemVicePresidente).HasColumnName("tem_vice_presidente").HasComment("Indica se a banca tem vice-presidente.");
        regra.OwnsOne(r => r.FaixaDeIntegrantes, ConfigurarFaixa);
        regra.Property(r => r.Suplentes).HasColumnName("regra_deliberacao_suplentes").IsRequired().HasComment("Quantidade de suplentes da banca.");
        regra.Property(r => r.Quorum).HasColumnName("regra_deliberacao_quorum").HasComment("Quantidade mínima de integrantes para deliberar.");
        regra.Property(r => r.Criterio).HasColumnName("regra_deliberacao_criterio").HasComment("Critério da deliberação.");
        regra.Property(r => r.Desempate).HasColumnName("regra_deliberacao_desempate").HasComment("Regra de desempate da deliberação.");
        regra.Property(r => r.Encerramento).HasColumnName("regra_deliberacao_encerramento").HasComment("Regra de encerramento da deliberação.");
        regra.Property(r => r.SemUnanimidade).HasColumnName("regra_deliberacao_sem_unanimidade").HasComment("Regra aplicada quando não há unanimidade.");

        return regra;
    }

    private static void ConfigurarFaixa(OwnedNavigationBuilder<RegraDeDeliberacao, FaixaDeIntegrantes> faixa)
    {
        faixa.ClassificaPorPadrao(ClassificacaoDeProtecao.Interno);

        faixa.Property(f => f.Minimo).HasColumnName("minimo_de_integrantes").HasComment("Quantidade mínima de integrantes da banca.");
        faixa.Property(f => f.Maximo).HasColumnName("maximo_de_integrantes").HasComment("Quantidade máxima de integrantes da banca.");
    }
}
