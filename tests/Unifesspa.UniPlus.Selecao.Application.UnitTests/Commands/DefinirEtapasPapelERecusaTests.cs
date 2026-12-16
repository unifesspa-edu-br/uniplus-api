namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.CenariosDeDefinirEtapas;

public sealed class DefinirEtapasPapelERecusaTests
{
    private static readonly Guid TipoEtapa = new("00000000-0000-0000-0000-000000000001");
    private static readonly Guid TipoBanca = new("00000000-0000-0000-0000-000000000002");

    [Fact]
    public async Task Definir_NomeInvalidoEBancaIncompativel_AcumulaCamposECodigos()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();
        EtapaProcessoInput entrada = new(" ", "CONFERENCIA", TipoEtapa, 1, Produtos: [], Bancas: [new(TipoBanca) { ModalidadesDaConvocacao = ["AC"] }], Recursos: [], CondicaoDoPublico: PublicoAmplaConcorrencia());
        Result resultado = await Definicao().DefinirAsync(processo, new(processo.Id, [entrada]), new DateOnly(2026, 1, 1), CancellationToken.None);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("etapas[0].nome", "EtapaProcesso.NomeObrigatorio"),
            ("etapas[0].bancas[0].tipoBancaId", BancaErrorCodes.PapelIncompativelComEtapaDeConferencia));
    }

    private static DefinicaoDasEtapas Definicao()
    {
        ITipoBancaReader bancas = Substitute.For<ITipoBancaReader>();
        bancas.ObterPorIdAsync(TipoBanca, Arg.Any<CancellationToken>()).Returns(new TipoBancaView(TipoBanca, TipoDeBanca.Entrevista, "Entrevista", null, null, PapelDaBanca.AvaliaOMerito, false, false, []));
        TipoEtapaView tipo = new(TipoEtapa, "CONF", "Conferência", null, new(false, false, false, false, [], true));
        return new CadastrosDeApoioDeDefinirEtapas(TiposDeBanca: bancas, Modalidades: CadastrosVivos.Modalidades()).Definicao(ReaderDoTipo(tipo), RepositorioCom(ProcessoSemEtapas()));
    }

    [Theory]
    [InlineData(PapelDaBanca.AvaliaOMerito, true)]
    [InlineData(PapelDaBanca.ConfereEPedeReenvio, false)]
    public async Task Definir_BancaMantidaComOutraRecusa_UsaCopia(PapelDaBanca papel, bool recusado)
    {
        EtapaProcesso etapa = EtapaDeConferencia();
        ProcessoSeletivo processo = ProcessoComAsEtapas(EtapaDeProvaObjetiva("Prova"), etapa);
        TipoDeBancaCopiado copia = new(TipoBanca, TipoDeBanca.Entrevista, "Entrevista", papel, false, false, []);
        etapa.DefinirBancas([BancaDaEtapa.Criar(ChaveLocal.Criar("banca").Value!, copia, null)]);
        ITipoBancaReader bancas = Substitute.For<ITipoBancaReader>();
        DefinicaoDasEtapas definicao = new CadastrosDeApoioDeDefinirEtapas(TiposDeBanca: bancas, Modalidades: CadastrosVivos.Modalidades()).Definicao(ReaderPadrao(), RepositorioCom(processo));
        EtapaProcessoInput entrada = new(" ", "CONFERENCIA", TipoEtapa, 1, Id: etapa.Id, Produtos: [], Bancas: [new(TipoBanca, Id: etapa.Bancas.Single().Id) { ModalidadesDaConvocacao = ["AC"] }], Recursos: [], CondicaoDoPublico: PublicoAmplaConcorrencia());
        Result resultado = await definicao.DefinirAsync(processo, new(processo.Id, [entrada]), new DateOnly(2026, 1, 1), CancellationToken.None);
        (string?, string)[] esperado = recusado ? [("etapas[0].nome", "EtapaProcesso.NomeObrigatorio"), ("etapas[0].bancas[0].tipoBancaId", BancaErrorCodes.PapelIncompativelComEtapaDeConferencia)] : [("etapas[0].nome", "EtapaProcesso.NomeObrigatorio")];
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(esperado);
        await bancas.DidNotReceiveWithAnyArgs().ObterPorIdAsync(default, default);
    }

    [Fact]
    public async Task Definir_BancaMantidaCompativel_AceitaSemConsultarCadastro()
    {
        EtapaProcesso prova = EtapaDeProvaObjetiva("Prova");
        EtapaProcesso etapa = EtapaDeConferencia();
        ProcessoSeletivo processo = ProcessoComAsEtapas(prova, etapa);
        TipoDeBancaCopiado copia = new(TipoBanca, TipoDeBanca.Entrevista, "Entrevista", PapelDaBanca.ConfereEPedeReenvio, false, false, []);
        etapa.DefinirBancas([BancaDaEtapa.Criar(ChaveLocal.Criar("banca").Value!, copia, null)]);
        ITipoBancaReader bancas = Substitute.For<ITipoBancaReader>();
        DefinicaoDasEtapas definicao = new CadastrosDeApoioDeDefinirEtapas(TiposDeBanca: bancas, Modalidades: CadastrosVivos.Modalidades()).Definicao(ReaderPadrao(), RepositorioCom(processo));
        EtapaProcessoInput entrada = new("Conferência", "CONFERENCIA", TipoEtapa, 2, Id: etapa.Id, Produtos: [], Bancas: [new(TipoBanca, Id: etapa.Bancas.Single().Id) { ModalidadesDaConvocacao = ["AC"] }], Recursos: [], CondicaoDoPublico: PublicoAmplaConcorrencia());
        Result resultado = await definicao.DefinirAsync(processo, new(processo.Id, [EtapaInput("Prova", CaraterEtapa.Classificatoria, TipoProvaObjetivaOrigemId, 1, null, 1, prova.Id), entrada]), new DateOnly(2026, 1, 1), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue(string.Join(", ", resultado.Errors));
        processo.Etapas.Single(e => e.Id == etapa.Id).Bancas.Single().Tipo.Papel.Should().Be(PapelDaBanca.ConfereEPedeReenvio);
        await bancas.DidNotReceiveWithAnyArgs().ObterPorIdAsync(default, default);
    }

    [Fact]
    public async Task Definir_DuasEtapasComRecusasEPosicoesDiferentes_ConservaOrdem()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();
        EtapaProcessoInput primeira = new(" ", "CONFERENCIA", TipoEtapa, 1, Produtos: [], Bancas: [new(TipoBanca) { ModalidadesDaConvocacao = ["AC"] }], Recursos: [], CondicaoDoPublico: PublicoAmplaConcorrencia());
        EtapaProcessoInput segunda = new(" ", "CONFERENCIA", TipoEtapa, 2, Produtos: [], Bancas: [new(Guid.Empty) { ModalidadesDaConvocacao = ["AC"] }, new(TipoBanca) { ModalidadesDaConvocacao = ["AC"] }], Recursos: [], CondicaoDoPublico: PublicoAmplaConcorrencia());
        Result resultado = await Definicao().DefinirAsync(processo, new(processo.Id, [primeira, segunda]), new DateOnly(2026, 1, 1), CancellationToken.None);
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("etapas[0].nome", "EtapaProcesso.NomeObrigatorio"), ("etapas[1].nome", "EtapaProcesso.NomeObrigatorio"),
            ("etapas[0].bancas[0].tipoBancaId", BancaErrorCodes.PapelIncompativelComEtapaDeConferencia),
            ("etapas[1].bancas[1].tipoBancaId", BancaErrorCodes.PapelIncompativelComEtapaDeConferencia));
    }

    private static EtapaProcesso EtapaDeConferencia()
    {
        TipoEtapaSnapshot tipo = TipoEtapaSnapshot.CriarComCaracteristicas(TipoEtapa, "CONF", "Conferência", new(false, false, false, false, true)).Value!;
        EtapaProcesso etapa = EtapaProcesso.Criar(ChaveLocal.Criar("conferencia").Value!, new("Conferência", CaraterEtapa.Conferencia, tipo, 2, null), new(null, null, null, null, null, null, null)).Value!;
        return etapa;
    }
}
