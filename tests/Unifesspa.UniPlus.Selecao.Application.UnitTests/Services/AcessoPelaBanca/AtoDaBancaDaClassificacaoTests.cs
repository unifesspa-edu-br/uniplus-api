namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca.ConfiguracaoComConsultaAoInepDeTeste;

public sealed class AtoDaBancaDaClassificacaoTests
{
    private const string Fase = "CLASSIFICACAO";

    private readonly BancaRequerida _banca = BancasDeTeste.DaFase(TipoDeBanca.AvaliadoraDaClassificacao);

    [Fact(DisplayName = "A banca avaliadora da classificação leva a fase, a unidade e a versão, sem etapa")]
    public void DaClassificacao_BancaDaFase_LevaOsVinculos()
    {
        FaseCronograma fase = FaseSemHomologacao(Fase, _banca);
        ConfiguracaoVigente vigente = Vigente([fase]);

        AtoAutorizadoDaBanca ato = AtoAutorizadoDaBanca.DaClassificacao(vigente, fase.Id, _banca.Id)!;

        ato.Fase.Should().Be(new UnidadeDaFase(fase.Id, UnidadesDeTeste.Ceps.OrigemId));
        (ato.VersaoConfiguracaoId, ato.TipoFaseOrigemId).Should().Be((vigente.VersaoConfiguracaoId, fase.TipoFaseOrigemId));
        (ato.Vinculos.BancaId, ato.Vinculos.EtapaId).Should().Be((_banca.Id, null));
    }

    [Fact(DisplayName = "A banca de uma etapa da fase leva a etapa")]
    public void DaClassificacao_BancaDaEtapa_LevaAEtapa()
    {
        BancaDaEtapa daEtapa = BancasDeTeste.DaEtapa(TipoDeBanca.AvaliadoraDaClassificacao, Chave("avaliadora_da_etapa"));
        FaseCronograma fase = FaseSemHomologacao(Fase, _banca);
        EtapaProcesso etapa = Etapa("nota", "NOTA", notaDeOrigemNoEnem: false, Fase, [daEtapa]);

        AtoAutorizadoDaBanca.DaClassificacao(Vigente([fase], etapa), fase.Id, daEtapa.Id)!.Vinculos.EtapaId.Should().Be(etapa.Id);
    }

    [Fact(DisplayName = "A banca de outra fase, a que não existe e a que não avalia a classificação não têm ato")]
    public void DaClassificacao_BancaQueNaoServe_Nulo()
    {
        BancaRequerida deHomologacao = BancaDeHomologacao("homologacao");
        FaseCronograma fase = FaseSemHomologacao(Fase, _banca);
        FaseCronograma outra = FaseQueConfirmaOInep("HOMOLOGACAO", 2, 2026, [deHomologacao]);
        ConfiguracaoVigente vigente = Vigente([fase, outra], EtapaDaNota("HOMOLOGACAO"));

        AtoAutorizadoDaBanca.DaClassificacao(vigente, outra.Id, _banca.Id).Should().BeNull();
        AtoAutorizadoDaBanca.DaClassificacao(vigente, fase.Id, Guid.NewGuid()).Should().BeNull();
        AtoAutorizadoDaBanca.DaClassificacao(vigente, Guid.NewGuid(), _banca.Id).Should().BeNull();
        AtoAutorizadoDaBanca.DaClassificacao(vigente, outra.Id, deHomologacao.Id).Should().BeNull();
    }

    private static ConfiguracaoVigente Vigente(FaseCronograma[] fases, params EtapaProcesso[] etapas) => new(
        Guid.CreateVersion7(), 1, Configuracao(fases, etapas),
        DadosEdital.Criar("001/2027", DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddDays(30), Guid.CreateVersion7()).Value!,
        new Dictionary<string, TipoDeAtoCongelado>(), new Dictionary<string, DadoDerivadoCongelado>(), null!);
}
