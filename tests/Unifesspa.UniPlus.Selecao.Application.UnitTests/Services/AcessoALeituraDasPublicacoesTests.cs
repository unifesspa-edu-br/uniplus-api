namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;
using NSubstitute.Extensions;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Errors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CenarioDosProdutosPrevistos;

/// <summary>
/// Quem acompanha o processo na unidade dona lê todas as publicações; quem publica na unidade de uma fase lê as dela; quem
/// não alcança nada recebe a recusa do que não existe, com a tentativa registrada.
/// </summary>
public sealed class AcessoALeituraDasPublicacoesTests
{
    private static readonly string Acompanhar = PermissaoSelecao.ProcessosAcompanhar.Codigo;
    private static readonly string Publicar = PermissaoSelecao.DocumentosDaFasePublicar.Codigo;

    private readonly Guid _processoId = Guid.CreateVersion7();
    private readonly CenarioDoAcessoAsPublicacoes _cenario;
    private readonly ProdutoDaFase _itemDoCeps = ProdutoDaFase.Criar(Materia, null);
    private readonly ProdutoDaFase _itemDaCga = ProdutoDaFase.Criar(OutraMateria, null);
    private readonly ProdutoDaEtapa _itemDaEtapaDaCga = ProdutoDaEtapa.Criar(Materia, null);
    private readonly FaseCronograma _doCeps;
    private readonly FaseCronograma _daCga;
    private readonly FaseCronograma _semUnidade;
    private readonly EtapaProcesso _etapaDaCga;

    public AcessoALeituraDasPublicacoesTests()
    {
        _cenario = new CenarioDoAcessoAsPublicacoes(_processoId);
        _doCeps = FaseDaUnidade(UnidadesDeTeste.Ceps, Guid.CreateVersion7(), "INSCRICAO", 1, _itemDoCeps);
        _daCga = FaseDaUnidade(UnidadesDeTeste.Cga, Guid.CreateVersion7(), "HABILITACAO", 2, _itemDaCga);
        _semUnidade = FaseDaUnidade(null, Guid.CreateVersion7(), "MATRICULA", 3);
        _etapaDaCga = Etapa("Análise documental", "HABILITACAO", _itemDaEtapaDaCga);
        _cenario.Publicar([_doCeps, _daCga, _semUnidade], [_etapaDaCga]);
    }

    [Fact(DisplayName = "Quem acompanha o processo na unidade dona alcança todas as fases, e só publica onde tem a permissão da fase")]
    public async Task Dona_AlcancaTudo()
    {
        _cenario.QueAcompanhaOProcesso().QuePublicaNaUnidade(UnidadesDeTeste.Ceps.OrigemId);

        AlcanceDasPublicacoes alcance = (await DoProcessoAsync()).Value!;

        alcance.AlcancaOProcessoInteiro.Should().BeTrue();
        new[] { _doCeps, _daCga, _semUnidade }.Should().OnlyContain(f => alcance.AlcancaAFase(f.Id));
        alcance.FasesEmQuePublica.Select(static f => f.Id).Should().Equal(_doCeps.Id);
        alcance.PodePublicarNaFase(_daCga.Id).Should().BeFalse();
    }

    [Fact(DisplayName = "Quem só publica na unidade de uma fase alcança essa fase e nenhuma outra")]
    public async Task UnidadeDaFase_AlcancaSoAFaseDela()
    {
        _cenario.QuePublicaNaUnidade(UnidadesDeTeste.Cga.OrigemId);

        AlcanceDasPublicacoes alcance = (await DoProcessoAsync()).Value!;

        alcance.AlcancaOProcessoInteiro.Should().BeFalse();
        alcance.AlcancaAFase(_daCga.Id).Should().BeTrue();
        alcance.PodePublicarNaFase(_daCga.Id).Should().BeTrue();
        alcance.AlcancaAFase(_doCeps.Id).Should().BeFalse();
        alcance.AlcancaAFase(_semUnidade.Id).Should().BeFalse();
    }

    [Fact(DisplayName = "Quem alcança por uma das permissões não deixa registrada a negativa das outras")]
    public async Task AlgumaPermitida_NadaSeRegistra()
    {
        _cenario.QuePublicaNaUnidade(UnidadesDeTeste.Cga.OrigemId);

        await DoProcessoAsync();
        await DoItemAsync(DaCga);

        _cenario.Registrados.Should().BeEmpty();
    }

    [Fact(DisplayName = "Quem não alcança nada recebe a recusa do processo inexistente, e a negativa de cada alternativa é registrada de uma vez")]
    public async Task NadaAlcancado_RecusaERegistraTodasAsNegativas()
    {
        Result<AlcanceDasPublicacoes> recusa = await DoProcessoAsync();

        recusa.Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        _cenario.Registrados.Select(static r => (r.Permissao, r.ResourceId, r.Permitido)).Should().Equal(
            (Acompanhar, null, false), (Publicar, _doCeps.Id, false), (Publicar, _daCga.Id, false));
        _cenario.Registrados.Should().OnlyContain(r => r.ProcessoId == _processoId);
        await _cenario.Verificador.ReceivedWithAnyArgs(1).RegistrarDesfechoAsync(default!, default, default);
    }

    [Fact(DisplayName = "O processo inexistente recebe a mesma recusa, sem ler as fases, sem decidir e sem registrar")]
    public async Task ProcessoInexistente_MesmaRecusaSemRegistro()
    {
        Guid inexistente = Guid.CreateVersion7();

        Result<AlcanceDasPublicacoes> daLista = await _cenario.Servico().DoProcessoAsync(inexistente, CancellationToken.None);
        Result doItem = await _cenario.Servico().DoItemDoEditalAsync(inexistente, DaCga, CancellationToken.None);

        daLista.Error.Should().Be((await DoProcessoAsync()).Error);
        doItem.Error.Should().Be((await DoItemAsync(DaCga)).Error);
        await _cenario.Fases.DidNotReceive().DoProcessoAsync(inexistente, Arg.Any<CancellationToken>());
        _cenario.Registrados.Should().NotBeEmpty().And.OnlyContain(r => r.ProcessoId == _processoId);
    }

    [Fact(DisplayName = "No processo sem versão publicada só a unidade dona alcança as publicações")]
    public async Task SemVersaoPublicada_SoADona()
    {
        _cenario.Publicar([], []);
        _cenario.QuePublicaNaUnidade(UnidadesDeTeste.Cga.OrigemId);

        (await DoProcessoAsync()).Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        _cenario.Registrados.Should().ContainSingle().Which.Permissao.Should().Be(Acompanhar);

        _cenario.QueAcompanhaOProcesso();
        (await DoProcessoAsync()).Value!.AlcancaOProcessoInteiro.Should().BeTrue();
    }

    [Theory(DisplayName = "Entre as alternativas vale a permissão, depois a identidade incompleta, o impedimento, o aceite pendente e a negativa")]
    [InlineData(ResultadoDoAcesso.IdentidadeIncompleta, ResultadoDoAcesso.Impedido, ProcessoSeletivoErrorCodes.IdentidadeIncompleta)]
    [InlineData(ResultadoDoAcesso.Impedido, ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente, ProcessoSeletivoErrorCodes.ImpedidoPorInscricaoNoProcesso)]
    [InlineData(ResultadoDoAcesso.Negado, ResultadoDoAcesso.Impedido, ProcessoSeletivoErrorCodes.ImpedidoPorInscricaoNoProcesso)]
    public async Task DesfechosDiferentes_ValeODeMaiorPrioridade(ResultadoDoAcesso naDona, ResultadoDoAcesso naFase, string codigo)
    {
        _cenario.QueAcompanhaOProcesso(naDona).QuePublicaNaUnidade(UnidadesDeTeste.Cga.OrigemId, naFase);

        (await DoProcessoAsync()).Error!.Code.Should().Be(codigo);
        (await DoItemAsync(DaCga)).Error!.Code.Should().Be(codigo);
    }

    [Fact(DisplayName = "O aceite pendente do termo mantém a recusa própria dele")]
    public async Task AceitePendente_RecusaPropria()
    {
        _cenario.QuePublicaNaUnidade(UnidadesDeTeste.Cga.OrigemId, ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente);

        (await DoProcessoAsync()).Error.Should().Be(ErrosDoAcesso.AceiteDoTermoDeConfidencialidadePendente);
    }

    [Fact(DisplayName = "O impedimento por inscrição é registrado, e a identidade incompleta não")]
    public async Task ImpedimentoRegistra_IdentidadeIncompletaNao()
    {
        _cenario.QueAcompanhaOProcesso(ResultadoDoAcesso.IdentidadeIncompleta);
        await DoProcessoAsync();
        _cenario.Registrados.Should().BeEmpty();

        _cenario.QueAcompanhaOProcesso(ResultadoDoAcesso.Impedido);
        await DoProcessoAsync();
        _cenario.Registrados.Should().Contain(r => r.Permissao == Acompanhar && r.Resultado == ResultadoDoAcesso.Impedido);
    }

    [Fact(DisplayName = "Quem publica na unidade da fase alcança o item da fase e o da etapa dela, e não o de outra fase")]
    public async Task Item_AlcancadoPelaUnidadeDaFase()
    {
        _cenario.QuePublicaNaUnidade(UnidadesDeTeste.Cga.OrigemId);

        (await DoItemAsync(DaCga)).IsSuccess.Should().BeTrue();
        (await DoItemAsync(IdentidadeDoItemDoEdital.DaEtapa(_etapaDaCga, _itemDaEtapaDaCga).Chave)).IsSuccess.Should().BeTrue();
        (await DoItemAsync(DoCeps)).Error.Should().Be(ErrosDeAtoDoProcesso.NaoEncontrado());
    }

    [Fact(DisplayName = "Quem acompanha o processo alcança qualquer item, inclusive o que a versão não declara, que a leitura responde como inexistente")]
    public async Task Item_AlcancadoPelaDona()
    {
        _cenario.QueAcompanhaOProcesso();

        (await DoItemAsync(DoCeps)).IsSuccess.Should().BeTrue();
        (await DoItemAsync(null)).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "A recusa do item registra a negativa na unidade dona e na da fase do item; sem fase, só a da dona")]
    public async Task Item_NegativasRegistradas()
    {
        await DoItemAsync(DaCga);
        _cenario.Registrados.Select(static r => (r.Permissao, r.ResourceId)).Should().Equal((Acompanhar, null), (Publicar, _daCga.Id));

        Result semFase = await DoItemAsync(null);
        semFase.Error.Should().Be(ErrosDeAtoDoProcesso.NaoEncontrado());
        _cenario.Registrados.Skip(2).Should().ContainSingle().Which.Permissao.Should().Be(Acompanhar);
    }

    [Fact(DisplayName = "A falha ao registrar a negativa não vira recusa comum: segue para quem responde a indisponibilidade")]
    public async Task RegistroIndisponivel_Propaga()
    {
        _cenario.Verificador.Configure().RegistrarDesfechoAsync(default!, default, default)
            .ReturnsForAnyArgs(_ => Task.FromException(new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("registro indisponível"))));

        Func<Task> daLista = DoProcessoAsync;
        Func<Task> doItem = () => DoItemAsync(DaCga);

        await daLista.Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
        await doItem.Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
    }

    private Task<Result<AlcanceDasPublicacoes>> DoProcessoAsync() => _cenario.Servico().DoProcessoAsync(_processoId, CancellationToken.None);

    private string DaCga => IdentidadeDoItemDoEdital.DaFase(_daCga, _itemDaCga).Chave;

    private string DoCeps => IdentidadeDoItemDoEdital.DaFase(_doCeps, _itemDoCeps).Chave;

    private Task<Result> DoItemAsync(string? chave) => _cenario.Servico().DoItemDoEditalAsync(_processoId, chave, CancellationToken.None);
}
