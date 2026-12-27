namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

public sealed class DecisoesPublicadasDoRecursoTests
{
    private readonly CenarioDoRecurso _recurso = new();
    private readonly CenarioDaBancaQueJulga _banca = new();
    private readonly IJulgamentosDoDefinitivoRepository _publicadas = Substitute.For<IJulgamentosDoDefinitivoRepository>();

    [Fact(DisplayName = "Sem decisão publicada, a lista fica vazia e os demais dados do recurso permanecem iguais")]
    public async Task SemPublicacao_MantemOsDadosDoRecurso()
    {
        (await _recurso.Apresentar(CenarioDoRecurso.Pedido())).IsSuccess.Should().BeTrue();
        RecursoDto anterior = await _recurso.ObterRecurso();
        RecursoDto resposta = await Resposta();
        resposta.DecisoesPublicadas.Should().BeEmpty();
        resposta.Should().BeEquivalentTo(anterior);
    }

    [Fact(DisplayName = "Quem não é titular recebe a mesma recusa sem consultar decisões publicadas")]
    public async Task OutraConta_RecusaAntesDeConsultarDecisoes()
    {
        (await _recurso.Apresentar(CenarioDoRecurso.Pedido())).IsSuccess.Should().BeTrue();
        _recurso.Usuario.UserId.Returns("outra-conta");
        Result<RecursoLido> anterior = await _recurso.Consulta.ObterAsync(CenarioDoRecurso.ProcessoId, _recurso.Prazo.Id, CancellationToken.None);
        Result<RecursoDto> resposta = await Consultar();
        resposta.IsFailure.Should().BeTrue();
        resposta.Error.Should().BeEquivalentTo(anterior.Error);
        await _publicadas.DidNotReceiveWithAnyArgs().ListarDecisoesPublicadasAsync(default, [], default);
    }

    [Fact(DisplayName = "Recurso não apresentado recebe a mesma recusa sem consultar decisões publicadas")]
    public async Task SemRecurso_RecusaAntesDeConsultarDecisoes()
    {
        Result<RecursoLido> anterior = await _recurso.Consulta.ObterAsync(CenarioDoRecurso.ProcessoId, _recurso.Prazo.Id, CancellationToken.None);
        Result<RecursoDto> resposta = await Consultar();
        resposta.IsFailure.Should().BeTrue();
        resposta.Error.Should().BeEquivalentTo(anterior.Error);
        await _publicadas.DidNotReceiveWithAnyArgs().ListarDecisoesPublicadasAsync(default, [], default);
    }

    [Theory(DisplayName = "O resultado publicado apresenta o código e o rótulo correspondentes")]
    [InlineData(SentidoDoMotivo.Favoravel, "DEFERIDO", "Deferido")]
    [InlineData(SentidoDoMotivo.Desfavoravel, "INDEFERIDO", "Indeferido")]
    public async Task Publicada_ApresentaResultado(SentidoDoMotivo sentido, string codigo, string rotulo)
    {
        await Preparar(sentido);
        DecisaoPublicadaDto decisao = (await Resposta()).DecisoesPublicadas.Should().ContainSingle().Subject;
        decisao.Resultado.Codigo.Should().Be(codigo);
        decisao.Resultado.Rotulo.Should().Be(rotulo);
        ConferirMotivo(decisao);
        decisao.Justificativa.Should().Be("Primeiro parágrafo.\n\nSegundo parágrafo.");
        decisao.PublicadaEm.Should().Be(CenarioDoRecurso.PublicadoEm);
        decisao.Decisao.Should().Be(CenarioDoRecurso.Classificacao);
        decisao.Banca.Codigo.Should().Be("BANCA_ANALISE_RECURSOS");
        decisao.Banca.Nome.Should().Be("Banca de análise de recursos");
        decisao.UnidadeResponsavel.Should().Be("Centro de Processos Seletivos");
        await _banca.Motivos.Received(1).ListarDaVersaoPublicadaAsync(CenarioDoRecurso.ProcessoId, _banca.VersaoRegente.NumeroVersao, Arg.Any<CancellationToken>());
        await _banca.Processos.DidNotReceiveWithAnyArgs().ObterVersaoVigenteAsync(default, default, default);
    }

    [Fact(DisplayName = "Quando só uma das decisões foi publicada, a resposta traz somente essa decisão")]
    public async Task PublicacaoParcial_DevolveApenasADecisaoPublicada()
    {
        await Preparar(SentidoDoMotivo.Favoravel);
        RecursoApresentado apresentado = await _recurso.Recursos.ObterAsync(_recurso.Inscricao.Id, _recurso.Prazo.Id) ?? throw new InvalidOperationException();
        DecisaoContestada primeira = apresentado.DecisoesAtuais().Single();
        DecisaoContestada segunda = DecisaoContestada.Criar(primeira.Lugar, primeira.TipoDeDecisao, null, Guid.CreateVersion7());
        apresentado.Alterar(_recurso.Prazo, "123", new([primeira, segunda], apresentado.VersaoAtual.Conteudo), _recurso.Relogio.GetUtcNow()).IsSuccess.Should().BeTrue();
        RecursoDto resposta = await Resposta();
        resposta.Decisoes.Should().HaveCount(2);
        resposta.DecisoesPublicadas.Should().ContainSingle().Which.Decisao.Should().Be(CenarioDoRecurso.Classificacao);
        Guid[] ids = [.. apresentado.Decisoes.Select(static decisao => decisao.Id)];
        await _publicadas.Received(1).ListarDecisoesPublicadasAsync(apresentado.Id, Arg.Is<IReadOnlyCollection<Guid>>(itens => itens.SequenceEqual(ids)), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O resultado do recurso declara exatamente os dois códigos e rótulos")]
    public void ResultadoDoRecurso_TemDoisCodigosERotulos()
    {
        Enum.GetValues<ResultadoDoRecurso>().Select(static valor => (valor.Codigo(), valor.Rotulo())).Should().BeEquivalentTo(
            new[] { ("DEFERIDO", "Deferido"), ("INDEFERIDO", "Indeferido") });
    }

    [Fact(DisplayName = "A resposta serializada contém somente os campos públicos da decisão")]
    public async Task Publicada_ContemSomenteCamposPermitidos()
    {
        await Preparar(SentidoDoMotivo.Favoravel);
        JsonElement json = JsonSerializer.SerializeToElement(await Resposta(), JsonSerializerOptions.Web);
        JsonElement decisao = json.GetProperty("decisoesPublicadas")[0];
        decisao.EnumerateObject().Select(static propriedade => propriedade.Name).Should().BeEquivalentTo(
            "decisao", "resultado", "motivo", "justificativa", "banca", "unidadeResponsavel", "publicadaEm");
        decisao.GetProperty("decisao").EnumerateObject().Select(static propriedade => propriedade.Name).Should().BeEquivalentTo(
            "tipoFaseOrigemId", "etapaProcessoId", "tipoDeDecisao", "alvo", "chamadaId");
        decisao.GetProperty("resultado").EnumerateObject().Select(static propriedade => propriedade.Name).Should().BeEquivalentTo("codigo", "rotulo");
        decisao.GetProperty("motivo").EnumerateObject().Select(static propriedade => propriedade.Name).Should().BeEquivalentTo("codigo", "descricao", "itensDoEdital");
        decisao.GetProperty("banca").EnumerateObject().Select(static propriedade => propriedade.Name).Should().BeEquivalentTo("codigo", "nome");
    }

    [Fact(DisplayName = "Se a justificativa não pode ser decifrada, a consulta inteira falha")]
    public async Task JustificativaIlegivel_FalhaAConsulta()
    {
        await Preparar(SentidoDoMotivo.Favoravel);
        _banca.Cifrador.DecifrarAsync(Arg.Any<TextoSensivelCifrado>(), Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("Falha ao decifrar."));
        Func<Task> consultar = async () => await Consultar();
        await consultar.Should().ThrowAsync<InvalidOperationException>().WithMessage("Falha ao decifrar.");
    }

    [Fact(DisplayName = "A consulta envia à porta os identificadores das decisões da versão atual")]
    public async Task Consulta_EnviaIdsDasDecisoesAtuais()
    {
        (await _recurso.Apresentar(CenarioDoRecurso.Pedido())).IsSuccess.Should().BeTrue();
        RecursoApresentado apresentado = await _recurso.Recursos.ObterAsync(_recurso.Inscricao.Id, _recurso.Prazo.Id) ?? throw new InvalidOperationException();
        Guid[] ids = [.. apresentado.Decisoes.Where(d => d.VersaoEmQueEntrou <= apresentado.VersaoAtual.Numero).Select(d => d.Id)];
        (await Consultar()).IsSuccess.Should().BeTrue();
        await _publicadas.Received(1).ListarDecisoesPublicadasAsync(apresentado.Id, Arg.Is<IReadOnlyCollection<Guid>>(itens => itens.SequenceEqual(ids)), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A representação textual da decisão publicada não revela a justificativa")]
    public async Task TextoDaDecisao_NaoRevelaJustificativa()
    {
        await Preparar(SentidoDoMotivo.Favoravel);
        DecisaoPublicadaDto decisao = (await Resposta()).DecisoesPublicadas.Should().ContainSingle().Subject;
        decisao.ToString().Should().NotContain(decisao.Justificativa);
    }

    private async Task Preparar(SentidoDoMotivo sentido)
    {
        (await _recurso.Apresentar(CenarioDoRecurso.Pedido())).IsSuccess.Should().BeTrue();
        MotivoDeDecisaoDoProcesso motivo = _banca.Motivo(sentido);
        _banca.Processos.ObterVersaoDoProcessoAsync(CenarioDoRecurso.ProcessoId, _banca.VersaoRegente.Id, Arg.Any<CancellationToken>()).Returns(_banca.VersaoRegente);
        _banca.Motivos.ListarDaVersaoPublicadaAsync(CenarioDoRecurso.ProcessoId, _banca.VersaoRegente.NumeroVersao, Arg.Any<CancellationToken>()).Returns([motivo]);
        _banca.Cifrador.DecifrarAsync(Arg.Any<TextoSensivelCifrado>(), Arg.Any<CancellationToken>()).Returns(TextoSensivel.Criar("Primeiro parágrafo.\n\nSegundo parágrafo."));
        DecisaoPublicadaDoRecurso decisao = CriarDecisaoPublicada(sentido, motivo);
        _publicadas.ListarDecisoesPublicadasAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([decisao]);
    }

    private DecisaoPublicadaDoRecurso CriarDecisaoPublicada(SentidoDoMotivo sentido, MotivoDeDecisaoDoProcesso motivo) => new()
    {
        DecisaoRecorrida = _banca.Julgamento.Contestada,
        Sentido = sentido,
        MotivoId = motivo.MotivoDeDecisaoOrigemId,
        ItensDoEdital = ["2.1", "3.2"],
        Justificativa = CenarioDaBancaQueJulga.JustificativaCifrada,
        VersaoRegenteId = _banca.VersaoRegente.Id,
        BancaId = CenarioDaBancaQueJulga.BancaId,
        PublicadaEm = CenarioDoRecurso.PublicadoEm
    };

    private Task<Result<RecursoDto>> Consultar() => ObterRecursoQueryHandler.Handle(new(CenarioDoRecurso.ProcessoId, _recurso.Prazo.Id),
        _recurso.Consulta, _recurso.Documentos, new DecisoesPublicadasDoRecurso(_publicadas,
            new ConfiguracaoVigenteDoProcesso(_banca.Processos, new EnvelopeCodec()), _banca.Motivos, _banca.Cifrador), _recurso.Relogio, CancellationToken.None);

    private static void ConferirMotivo(DecisaoPublicadaDto decisao)
    {
        MotivoDaDecisaoPublicadaDto motivo = decisao.Motivo ?? throw new InvalidOperationException();
        motivo.Codigo.Should().Be("MOTIVO_DE_TESTE");
        motivo.Descricao.Should().Be("Motivo fictício");
        motivo.ItensDoEdital.Should().Equal("2.1", "3.2");
    }

    private async Task<RecursoDto> Resposta() => (await Consultar()).Value ?? throw new InvalidOperationException();
}
