namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Bancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.FasesDoCronogramaDeTeste;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.CenariosDeDefinirEtapas;

public sealed class SubstituicaoDoImpedimentoDasBancasTests
{
    private static readonly Guid TipoDeBancaId = new("5b0c1f6e-2a4d-4e7b-9c31-0d8f6a2b4c10");
    private static readonly TipoBancaView Tipo = new(TipoDeBancaId, TipoDeBanca.Entrevista, "Entrevista", null, null, PapelDaBanca.AvaliaOMerito, false, false, []);
    private static readonly DateOnly DataDeReferencia = new(2026, 1, 1);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DefinirFases_DocumentoSemOImpedimento_RetiraADeclaracaoDaBancaExistente(bool declaracao)
    {
        CenarioDoCronogramaDeFases cenario = CenarioDaFase();
        FaseCronogramaInput fase = cenario.CadastrarFase(TipoFaseDoResultadoFinal()) with { BancasRequeridas = [new BancaRequeridaInput(Tipo.Id, [], null) { ImpedeQuemAvaliouDeJulgarORecurso = declaracao, ModalidadesDaConvocacao = ["AC"] }] };
        (await cenario.DefinirFasesAsync(fase)).IsSuccess.Should().BeTrue();
        BancaRequerida gravada = cenario.Processo.CronogramaFases.Single().BancasRequeridas.Single();
        gravada.ImpedeQuemAvaliouDeJulgarORecurso.Should().Be(declaracao);

        (await cenario.DefinirFasesAsync(fase with { BancasRequeridas = [new BancaRequeridaInput(Tipo.Id, [], null, gravada.Id) { ModalidadesDaConvocacao = ["AC"] }] })).IsSuccess.Should().BeTrue();

        FaseCronograma resultante = cenario.Processo.CronogramaFases.Single();
        resultante.BancasRequeridas.Single().Id.Should().Be(gravada.Id);
        resultante.BancasRequeridas.Single().ImpedeQuemAvaliouDeJulgarORecurso.Should().BeNull();
        ApoioDaProjecaoDasBancas.ProjetarFase(resultante, QuantidadesDeTeste.Nenhuma).BancasRequeridas.Single().ImpedeQuemAvaliouDeJulgarORecurso.Should().BeNull();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DefinirEtapas_DocumentoSemOImpedimento_RetiraADeclaracaoDaBancaExistente(bool declaracao)
    {
        EtapaProcesso etapa = EtapaDeProvaObjetiva("Prova");
        ProcessoSeletivo processo = ProcessoComAEtapa(etapa);
        EtapaProcessoInput entrada = EtapaInput("Prova", CaraterEtapa.Classificatoria, TipoProvaObjetivaOrigemId, 1m, null, 1, etapa.Id) with { Bancas = [new BancaDaEtapaInput(Tipo.Id) { ImpedeQuemAvaliouDeJulgarORecurso = declaracao, ModalidadesDaConvocacao = ["AC"] }] };
        (await DefinirEtapasAsync(processo, entrada)).IsSuccess.Should().BeTrue();
        BancaDaEtapa gravada = processo.Etapas.Single().Bancas.Single();
        gravada.ImpedeQuemAvaliouDeJulgarORecurso.Should().Be(declaracao);

        (await DefinirEtapasAsync(processo, entrada with { Bancas = [new BancaDaEtapaInput(Tipo.Id, Id: gravada.Id) { ModalidadesDaConvocacao = ["AC"] }] })).IsSuccess.Should().BeTrue();

        ConferirEtapaSemImpedimento(processo.Etapas.Single(), gravada.Id);
    }

    private static CenarioDoCronogramaDeFases CenarioDaFase()
    {
        CenarioDoCronogramaDeFases cenario = CenarioDoCronogramaDeFases.EmRascunho().ComTipoDeAto(TipoAtoDaClassificacao());
        cenario.TipoBancaReader.ObterPorIdAsync(Tipo.Id, Arg.Any<CancellationToken>()).Returns(Tipo);
        return cenario;
    }

    private static Task<Unifesspa.UniPlus.Kernel.Results.Result> DefinirEtapasAsync(ProcessoSeletivo processo, EtapaProcessoInput entrada)
    {
        ITipoBancaReader tipos = Substitute.For<ITipoBancaReader>();
        tipos.ObterPorIdAsync(Tipo.Id, Arg.Any<CancellationToken>()).Returns(Tipo);
        DefinicaoDasEtapas definicao = new CadastrosDeApoioDeDefinirEtapas(TiposDeBanca: tipos, Modalidades: CadastrosVivos.Modalidades()).Definicao(ReaderPadrao(), RepositorioCom(processo));
        return definicao.DefinirAsync(processo, new(processo.Id, [entrada]), DataDeReferencia, CancellationToken.None);
    }

    private static void ConferirEtapaSemImpedimento(EtapaProcesso etapa, Guid id)
    {
        etapa.Bancas.Single().Id.Should().Be(id);
        etapa.Bancas.Single().ImpedeQuemAvaliouDeJulgarORecurso.Should().BeNull();
        ApoioDaProjecaoDasBancas.ProjetarEtapa(etapa).Bancas.Single().ImpedeQuemAvaliouDeJulgarORecurso.Should().BeNull();
    }
}
