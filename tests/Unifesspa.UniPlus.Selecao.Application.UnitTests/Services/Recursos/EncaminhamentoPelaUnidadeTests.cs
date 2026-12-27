namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class EncaminhamentoPelaUnidadeTests
{
    private readonly CenarioDoRecursoDeUmaChamada _apoio = new();
    private readonly IVerificadorDeAcesso _verificador = Substitute.For<IVerificadorDeAcesso>();
    private readonly IPrazoDeRecursoRepository _prazos = Substitute.For<IPrazoDeRecursoRepository>();
    private readonly PessoaDaBanca _pessoa = new("emissor-de-teste", "conta-de-teste");
    private JulgamentoDeRecurso _julgamento = null!;
    private JulgamentoSobAcesso _alvo = null!;
    private EncaminhamentoPelaUnidade _servico = null!;

    [Fact]
    public async Task Handle_EncaminharRecurso_RepassaAlvoSemPessoa()
    {
        await PrepararAsync();
        Result resultado = await EncaminharRecursoCommandHandler.Handle(new(_alvo), _servico, _verificador, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        await _apoio.Cenario.Julgamentos.Received().ObterParaEncaminharAsync(_alvo.ProcessoSeletivoId, _alvo.JulgamentoId, Arg.Any<CancellationToken>());
        _julgamento.EncaminhamentoAtual!.IndicadoPorContaId.Should().BeNull();
    }

    [Fact]
    public async Task Handle_IndicarBancaDoRecurso_RepassaAlvoBancaEPessoa()
    {
        await PrepararAsync();
        _apoio.Cenario.Modo(FormaEmVigor.SemDefinicao);
        IUserContext usuario = Substitute.For<IUserContext>();
        usuario.Issuer.Returns(_pessoa.Emissor);
        usuario.UserId.Returns(_pessoa.ContaId);
        Guid banca = _apoio.Habilitacao.BancaDeRecursosDaFase;
        Result resultado = await IndicarBancaDoRecursoCommandHandler.Handle(new(_alvo, banca), _servico, _verificador,
            new AutoriaDoAto(usuario, _apoio.Cenario.Relogio), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        await _apoio.Cenario.Julgamentos.Received().ObterParaEncaminharAsync(_alvo.ProcessoSeletivoId, _alvo.JulgamentoId, Arg.Any<CancellationToken>());
        _julgamento.EncaminhamentoAtual!.IndicadoPorContaId.Should().Be(_pessoa.ContaId);
        _julgamento.EncaminhamentoAtual.BancaId.Should().Be(banca);
    }

    [Fact]
    public async Task EncaminharAsync_Automatico_GravaSemIndicacao()
    {
        await PrepararAsync();
        Result resultado = await EncaminharAsync();
        resultado.IsSuccess.Should().BeTrue();
        _julgamento.EncaminhamentoAtual!.IndicadoPorContaId.Should().BeNull();
        await _apoio.Cenario.UnidadeDeTrabalho.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task IndicarAsync_ManualOuSemModo_GravaPessoaEInstante(bool manual)
    {
        await PrepararAsync();
        _apoio.Cenario.Modo(manual ? new FormaEmVigor(FormaDeEncaminhamento.Manual, 1) : FormaEmVigor.SemDefinicao);
        Result resultado = await IndicarAsync(_apoio.Habilitacao.BancaDeRecursosDaFase);
        resultado.IsSuccess.Should().BeTrue();
        _julgamento.EncaminhamentoAtual!.IndicadoPorContaId.Should().Be(_pessoa.ContaId);
        _julgamento.EncaminhamentoAtual.EncaminhadoEm.Should().Be(_apoio.Cenario.Relogio.GetUtcNow());
        await _apoio.Cenario.UnidadeDeTrabalho.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EncaminharAsync_JaEncaminhadoEmUmaDasLeituras_RecusaSemGravar(bool segunda)
    {
        await PrepararAsync();
        JulgamentoDeRecurso encaminhado = _apoio.ComRecurso(_apoio.Habilitacao.Documental, TipoMotivoDeDecisao.AnaliseDocumental);
        encaminhado.Encaminhar(Guid.CreateVersion7(), Guid.CreateVersion7(), _apoio.Cenario.Relogio.GetUtcNow());
        _apoio.Cenario.Julgamentos.ObterParaEncaminharAsync(default, default, default)
            .ReturnsForAnyArgs(segunda ? _julgamento : encaminhado, encaminhado);
        Result resultado = await EncaminharAsync();
        resultado.Error!.Code.Should().Be(JulgamentoDeRecursoErrors.JaEncaminhado().Code);
        await NaoGravouAsync();
    }

    [Fact]
    public async Task EncaminharAsync_JulgamentoAusente_RecusaSemGravar()
    {
        await PrepararAsync();
        _apoio.Cenario.Julgamentos.ObterParaEncaminharAsync(default, default, default).ReturnsForAnyArgs((JulgamentoDeRecurso?)null);
        Result resultado = await EncaminharAsync();
        resultado.Error!.Code.Should().Be(AcessoAoProcesso.NaoEncontrado().Code);
        await NaoGravouAsync();
    }

    [Fact]
    public async Task EncaminharAsync_JulgamentoDecidido_RecusaSemGravar()
    {
        await PrepararAsync();
        JulgamentoDecididoDeTeste.Decidir(_julgamento);
        Result resultado = await EncaminharAsync();
        resultado.Error!.Code.Should().Be(JulgamentoDeRecursoErrors.JaEncaminhado().Code);
        await NaoGravouAsync();
    }

    [Theory]
    [InlineData(ResultadoDoAcesso.Negado)]
    [InlineData(ResultadoDoAcesso.Impedido)]
    public async Task EncaminharAsync_AcessoPerdido_RecusaSemLerJulgamento(ResultadoDoAcesso acesso)
    {
        await PrepararAsync();
        _verificador.ExigirAsync(default!, default, default).ReturnsForAnyArgs(acesso);
        Result resultado = await EncaminharAsync();
        resultado.Error!.Code.Should().Be(acesso == ResultadoDoAcesso.Impedido
            ? AcessoAoProcesso.ImpedidoPorInscricao.Code : AcessoAoProcesso.NaoEncontrado().Code);
        await _apoio.Cenario.Julgamentos.DidNotReceiveWithAnyArgs().ObterParaEncaminharAsync(default, default, default);
        await NaoGravouAsync();
    }

    [Fact]
    public async Task IndicarAsync_BancaNaoDeclarada_TravaBancaERecusaSemGravar()
    {
        await PrepararAsync();
        _apoio.Cenario.Modo(FormaEmVigor.SemDefinicao);
        Guid outra = Guid.CreateVersion7();
        Result resultado = await IndicarAsync(outra);
        resultado.IsFailure.Should().BeTrue();
        await _apoio.Cenario.Composicoes.Received().TravarParaEncaminharAsync(_apoio.Processo,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(outra)), Arg.Any<CancellationToken>());
        await NaoGravouAsync();
    }

    [Fact]
    public async Task EncaminharAsync_ForaDeChamadaComUmaBanca_GravaVersaoDoUltimoPrazo()
    {
        await PrepararForaDeChamadaAsync();
        Result resultado = await EncaminharAsync();
        resultado.IsSuccess.Should().BeTrue();
        _julgamento.EncaminhamentoAtual!.VersaoRegenteId.Should().Be(CenarioDoRecursoDeUmaChamada.VersaoDoPrazo);
        await _apoio.Cenario.UnidadeDeTrabalho.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task IndicarAsync_ForaDeChamadaComUmaBanca_RecusaSemGravar()
    {
        await PrepararForaDeChamadaAsync();
        Result resultado = await IndicarAsync(_apoio.Habilitacao.BancaDeRecursosDaFase);
        resultado.Error!.Code.Should().Be(JulgamentoDeRecursoErrors.AnaliseAutomatica().Code);
        await NaoGravouAsync();
    }

    private async Task PrepararForaDeChamadaAsync()
    {
        await PrepararAsync();
        DecisaoContestada contestada = DecisaoContestada.Criar(_julgamento.Contestada.Lugar, TipoMotivoDeDecisao.AnaliseDocumental, null, null);
        _julgamento = JulgamentoDeRecurso.Abrir(_apoio.Processo, _apoio.Inscricao, contestada, _apoio.Cenario.Relogio.GetUtcNow());
        _apoio.Cenario.Recorrer(_julgamento, _apoio.Cenario.Relogio.GetUtcNow().AddDays(-1), Guid.CreateVersion7());
        _apoio.Cenario.Recorrer(_julgamento, _apoio.Cenario.Relogio.GetUtcNow(), CenarioDoRecursoDeUmaChamada.VersaoDoPrazo);
        PrepararPrazos();
        _alvo = _alvo with { JulgamentoId = _julgamento.Id };
        _apoio.Cenario.Julgamentos.ObterParaEncaminharAsync(default, default, default).ReturnsForAnyArgs(_julgamento);
    }

    private void PrepararPrazos()
    {
        Guid primeira = _julgamento.Recursos[0].DecisaoRecorridaId;
        Guid ultima = _julgamento.Recursos[^1].DecisaoRecorridaId;
        DateTimeOffset agora = _apoio.Cenario.Relogio.GetUtcNow();
        Dictionary<Guid, PrazoDaDecisaoRecorrida> prazos = new()
        {
            [primeira] = new(agora.AddDays(-1), agora, Guid.CreateVersion7()),
            [ultima] = new(agora, agora, CenarioDoRecursoDeUmaChamada.VersaoDoPrazo),
        };
        _prazos.ObterPrazosDasDecisoesAsync(default!, default).ReturnsForAnyArgs(prazos);
    }

    private async Task PrepararAsync()
    {
        ConfiguracaoPublicada configuracao = _apoio.Habilitacao.Publicar();
        Guid versaoId = _apoio.Convocar(_apoio.Chamada, configuracao);
        _julgamento = _apoio.ComRecurso(_apoio.Habilitacao.Documental, TipoMotivoDeDecisao.AnaliseDocumental);
        VersaoConfiguracao versao = (await _apoio.Cenario.Processos.ObterVersaoDoProcessoAsync(_apoio.Processo, versaoId, CancellationToken.None))!;
        _apoio.Cenario.Processos.ObterVersaoVigenteAsync(default, default, default).ReturnsForAnyArgs(versao);
        _apoio.Cenario.Julgamentos.ObterEnderecoAsync(default, default, default).ReturnsForAnyArgs(new EnderecoDoJulgamento(_apoio.Processo, _julgamento.Contestada.Lugar));
        _apoio.Cenario.Julgamentos.ObterParaEncaminharAsync(default, default, default).ReturnsForAnyArgs(_julgamento);
        _verificador.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);
        FaseCronograma fase = configuracao.Cronograma.CronogramaFases.Single();
        _alvo = new(_apoio.Processo, _julgamento.Id, new(fase.Id, fase.UnidadeResponsavel!.OrigemId));
        CriarServico();
    }

    private void CriarServico()
    {
        ConfiguracaoVigenteDoProcesso vigente = new(_apoio.Cenario.Processos, _apoio.Cenario.LeitorDaChamada);
        DistribuicaoDoRecursoDeChamada distribuicao = new(new BancasDoRecursoDaChamada(_apoio.Cenario.Convocacoes, vigente), _apoio.Cenario.Formas, _apoio.Cenario.Aptidao);
        CadastroDaBancaSobTrava cadastro = new(null!, _apoio.Cenario.Composicoes, _apoio.Cenario.Cadastros);
        _servico = new(_apoio.Cenario.Processos, _apoio.Cenario.Julgamentos, new(_apoio.Cenario.Julgamentos, vigente, _apoio.Cenario.Relogio),
            new(distribuicao, new(_prazos, vigente), cadastro, _apoio.Cenario.Relogio),
            new(_apoio.Cenario.Julgamentos, _apoio.Cenario.UnidadeDeTrabalho), _apoio.Cenario.Relogio);
    }

    private Task<Result> EncaminharAsync() => _servico.EncaminharAsync(_verificador, _alvo, CancellationToken.None);

    private Task<Result> IndicarAsync(Guid banca) => _servico.IndicarAsync(_verificador, _alvo, banca, _pessoa, CancellationToken.None);

    private async Task NaoGravouAsync() =>
        await _apoio.Cenario.UnidadeDeTrabalho.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
}
