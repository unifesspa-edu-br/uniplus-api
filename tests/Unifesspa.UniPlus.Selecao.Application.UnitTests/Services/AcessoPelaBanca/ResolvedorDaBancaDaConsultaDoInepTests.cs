namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca.ConfiguracaoComConsultaAoInepDeTeste;

public sealed class ResolvedorDaBancaDaConsultaDoInepTests
{
    private const string Fase = "NOTA";
    private readonly EtapaProcesso _etapa = EtapaDaNota(Fase);
    private BancaDaConsultaDoInepResolvida? Resolver(ConfiguracaoPublicada configuracao) =>
        ResolvedorDaBancaDaConsultaDoInep.Resolver(configuracao, _etapa.Id);

    [Fact]
    public void Resolver_BancaNaFase_RetornaBanca()
    {
        BancaRequerida banca = BancaDeImportacao("importacao");
        FaseCronograma fase = FaseQueConfirmaOInep(Fase, 1, 2026, [banca]);
        Resolver(Configuracao([fase], _etapa)).Should().Be(new BancaDaConsultaDoInepResolvida(banca.Id, fase.Id, null));
    }

    [Fact]
    public void Resolver_SemHomologacao_ResolveBanca()
    {
        BancaRequerida banca = BancaDeImportacao("importacao");
        FaseCronograma fase = FaseSemHomologacao(Fase, banca);
        Resolver(Configuracao([fase], _etapa)).Should().Be(new BancaDaConsultaDoInepResolvida(banca.Id, fase.Id, null));
    }

    [Fact]
    public void Resolver_BancaNaEtapa_RetornaBancaEEtapa()
    {
        BancaDaEtapa banca = BancaDeImportacaoNaEtapa("importacao");
        EtapaProcesso etapa = EtapaDaNota(Fase, banca);
        FaseCronograma fase = FaseQueConfirmaOInep(Fase, 1, 2026, []);
        ResolvedorDaBancaDaConsultaDoInep.Resolver(Configuracao([fase], etapa), etapa.Id)
            .Should().Be(new BancaDaConsultaDoInepResolvida(banca.Id, fase.Id, etapa.Id));
    }

    [Fact]
    public void Resolver_SemBanca_NaoResolve() =>
        Resolver(Configuracao([FaseQueConfirmaOInep(Fase, 1, 2026, [])], _etapa)).Should().BeNull();

    [Fact]
    public void Resolver_DuasBancas_NaoResolve() =>
        Resolver(Configuracao([FaseQueConfirmaOInep(Fase, 1, 2026, [BancaDeImportacao("a"), BancaDeImportacao("b")])], _etapa)).Should().BeNull();

    [Fact]
    public void Contextos_MesmaBancaEmDuasEtapas_DevolveUmaVez()
    {
        BancaRequerida banca = BancaDeImportacao("importacao");
        FaseCronograma fase = FaseQueConfirmaOInep(Fase, 1, 2026, [banca]);
        ResolvedorDaBancaDaConsultaDoInep.DasFasesQueConsultamOInep(Configuracao([fase], _etapa, EtapaDaNota(Fase)))
            .Should().ContainSingle().Which.BancaId.Should().Be(banca.Id);
    }
}
