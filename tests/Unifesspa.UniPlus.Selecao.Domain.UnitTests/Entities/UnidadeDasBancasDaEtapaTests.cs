namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

/// <summary>A etapa guarda uma cópia própria da unidade que cuida das bancas dela, e a declaração é opcional.</summary>
public sealed class UnidadeDasBancasDaEtapaTests
{
    [Fact]
    public void Criar_SemDeclaracao_FicaSemUnidade() => Etapa().UnidadeDasBancas.Should().BeNull();

    [Fact]
    public void DefinirUnidadeDasBancas_UnidadeDaFase_GuardaCopiaPropria()
    {
        EtapaProcesso etapa = Etapa();

        etapa.DefinirUnidadeDasBancas(UnidadesDeTeste.Ceps);

        etapa.UnidadeDasBancas.Should().Be(UnidadesDeTeste.Ceps).And.NotBeSameAs(UnidadesDeTeste.Ceps);
    }

    [Fact]
    public void DefinirUnidadeDasBancas_Nula_RetiraADeclaracao()
    {
        EtapaProcesso etapa = Etapa();
        etapa.DefinirUnidadeDasBancas(UnidadesDeTeste.Ceps);

        etapa.DefinirUnidadeDasBancas(null);

        etapa.UnidadeDasBancas.Should().BeNull();
    }

    [Fact]
    public void RecopiarUnidadeDasBancas_MesmaUnidadeRenomeada_AtualizaACopia()
    {
        EtapaProcesso etapa = Etapa();
        etapa.DefinirUnidadeDasBancas(UnidadesDeTeste.Ceps);
        UnidadeResponsavelSnapshot renomeada = new(UnidadesDeTeste.Ceps.OrigemId, "NOVO", "NV", "Nome novo");

        etapa.RecopiarUnidadeDasBancas(UnidadesDeTeste.Cga);
        etapa.UnidadeDasBancas.Should().Be(UnidadesDeTeste.Ceps, "a cópia só acompanha a mesma unidade");
        etapa.RecopiarUnidadeDasBancas(renomeada);

        etapa.UnidadeDasBancas.Should().Be(renomeada);
    }

    private static EtapaProcesso Etapa()
    {
        TipoEtapaSnapshot tipo = TipoEtapaSnapshot.Criar(
            Guid.CreateVersion7(), "PROVA_OBJETIVA", "Prova Objetiva", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: false, exigeCorrecaoIndependente: false).Value!;
        return EtapaProcesso.Criar(ChaveLocal.Criar("etapa").Value!, new IdentificacaoDaEtapa("Prova", CaraterEtapa.Classificatoria, tipo, 1, null),
            new DeclaracaoDaAvaliacaoDaEtapa(1m, null, null, null, null, null, null)).Value!;
    }
}
