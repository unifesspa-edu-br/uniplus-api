namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Bancas;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.FasesDoCronogramaDeTeste;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.CenariosDeDefinirEtapas;

public sealed class ChavesRepetidasNosPedidosTests
{
    private static readonly TipoBancaView Tipo = new(Guid.CreateVersion7(), TipoDeBanca.Entrevista, "Entrevista", null, null, PapelDaBanca.AvaliaOMerito, false, false, []);
    private static FakeTimeProvider Relogio() => new(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task DefinirFases_MesmaBancaMantidaDuasVezes_RecusaIdentificadorRepetido()
    {
        CenarioDoCronogramaDeFases cenario = CenarioDoCronogramaDeFases.EmRascunho().ComTipoDeAto(TipoAtoDaClassificacao());
        cenario.Relogio = Relogio();
        cenario.TipoBancaReader.ObterPorIdAsync(Tipo.Id, Arg.Any<CancellationToken>()).Returns(Tipo);
        FaseCronogramaInput fase = cenario.CadastrarFase(TipoFaseDoResultadoFinal()) with { BancasRequeridas = [new(Tipo.Id, [], null) { ModalidadesDaConvocacao = ["AC"] }] };
        (await cenario.DefinirFasesAsync(fase)).IsSuccess.Should().BeTrue();
        BancaRequerida gravada = cenario.Processo.CronogramaFases.Single().BancasRequeridas.Single();
        BancaRequeridaInput mantida = new(Tipo.Id, [], null, gravada.Id) { ModalidadesDaConvocacao = ["AC"] };
        Result resultado = await cenario.DefinirFasesAsync(fase with { BancasRequeridas = [mantida, mantida] });
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Contain(("fases[0].bancasRequeridas[1].id", "Banca.IdDuplicado"));
    }

    [Fact]
    public async Task DefinirEtapas_MesmaBancaMantidaDuasVezes_RecusaIdentificadorRepetido()
    {
        EtapaProcesso etapa = EtapaDeProvaObjetiva("Prova");
        ProcessoSeletivo processo = ProcessoComAEtapa(etapa);
        Unifesspa.UniPlus.Selecao.Domain.Interfaces.IProcessoSeletivoRepository repositorio = RepositorioCom(processo);
        DefinicaoDasEtapas definicao = new CadastrosDeApoioDeDefinirEtapas().Definicao(ReaderPadrao(), repositorio);
        etapa.DefinirBancas([BancaDaEtapa.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("banca").Value, new(Tipo.Id, TipoDeBanca.Entrevista, "Entrevista", PapelDaBanca.AvaliaOMerito, false, false, []), null)]);
        BancaDaEtapa gravada = etapa.Bancas.Single();
        BancaDaEtapaInput mantida = new(Tipo.Id, Id: gravada.Id);
        EtapaProcessoInput entrada = EtapaInput("Prova", CaraterEtapa.Classificatoria, TipoProvaObjetivaOrigemId, 1m, null, 1, etapa.Id) with { Bancas = [mantida, mantida] };
        Result resultado = await definicao.DefinirAsync(processo, new(processo.Id, [entrada]), new DateOnly(2026, 1, 1), CancellationToken.None);
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Contain(("etapas[0].bancas[1].id", "Banca.IdDuplicado"));
    }
}
