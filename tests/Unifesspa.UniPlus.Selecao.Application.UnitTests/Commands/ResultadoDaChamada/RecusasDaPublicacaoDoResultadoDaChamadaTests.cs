namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ResultadoDaChamada;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada.CenarioDoResultadoDaChamada;

/// <summary>Cada recusa da publicação do resultado de uma chamada e a ordem em que saem juntas.</summary>
public sealed class RecusasDaPublicacaoDoResultadoDaChamadaTests
{
    private static readonly DateOnly SemCobertura = new(2026, 3, 9);

    private readonly CenarioDaPublicacaoDoResultadoDaChamada _cenario = new();

    [Fact(DisplayName = "O já publicado na chamada encerra sozinho o pedido, e a outra chamada do mesmo item publica")]
    public async Task Publicar_JaPublicadoNaChamada_RecusaSoNela()
    {
        VersaoConfiguracao versao = _cenario.PublicarVersao();
        ChamadaPublicadaView publicada = _cenario.Chamadas.Chamar(versao);
        ChamadaPublicadaView outra = _cenario.Chamadas.Chamar(versao, numero: 2);
        _cenario.ConvocarSemBanca(publicada);
        _cenario.ConvocarComParecer(outra);
        _cenario.Chamadas.PublicarResultado(_cenario.Habilitacao, publicada);

        IReadOnlyList<FieldError> recusas = await _cenario.RecusasAsync(_cenario.Pedido(publicada) with { DocumentoPrincipalId = null, Assinante = null });

        recusas.Should().ContainSingle().Which.Error.Code.Should().Be(AtoDoProcessoErrorCodes.ProdutoJaPublicado);
        (await _cenario.PublicarAsync(_cenario.Pedido(outra))).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "A retificação que declara resultado novo do item não reabre a chamada já publicada")]
    public async Task Publicar_CicloNovoDeclaradoDepois_ContinuaPublicado()
    {
        ChamadaPublicadaView chamada = _cenario.Chamadas.Chamar(_cenario.PublicarVersao());
        _cenario.ConvocarComParecer(chamada);
        _cenario.Chamadas.PublicarResultado(_cenario.Habilitacao, chamada);
        _cenario.Chamadas.RetificarComCicloNovo(_cenario.Habilitacao);
        CiclosDosItensDoEdital ciclos = (await _cenario.Chamadas.Ciclos.LerAsync(_cenario.ProcessoId, numeroDaVersaoVigente: 2, CancellationToken.None)).Value!;
        ciclos.CicloVigenteDe(new OcorrenciaDaPublicacao(
            IdentidadeDoItemDoEdital.DaFase(_cenario.Habilitacao, _cenario.Habilitacao.Produtos.Single()).Chave, chamada.ChamadaId, BancaId: null))
            .Numero.Should().Be(2, "a declaração precisa ter aberto o ciclo do item");

        (await _cenario.RecusasAsync(_cenario.Pedido(chamada))).Should().ContainSingle()
            .Which.Error.Code.Should().Be(AtoDoProcessoErrorCodes.ProdutoJaPublicado);
    }

    [Fact(DisplayName = "No instante exato do fim do envio ainda não se publica, e a recusa dispensa a das bancas e a dos pareceres")]
    public async Task Publicar_NoInstanteDoFimDoEnvio_RecusaSoOPrazoDeEnvio()
    {
        ChamadaPublicadaView chamada = _cenario.Chamadas.Chamar(_cenario.PublicarVersao());
        _cenario.ConvocarSemBanca(chamada);
        _cenario.ConvocarNaBanca(chamada);
        _cenario.Chamadas.Agora = FimDoEnvio;

        Codigos(await _cenario.RecusasAsync(_cenario.Pedido(chamada))).Should().Equal(ResultadoDaChamadaErrorCodes.EnvioEmAberto);
    }

    [Fact(DisplayName = "O formulário com prazo maior que o da chamada mantém o envio aberto até o fim dele")]
    public async Task Publicar_FormularioComPrazoMaior_EsperaOFimDele()
    {
        DateTimeOffset fimDoFormulario = FimDoEnvio.AddDays(3);
        ChamadaPublicadaView chamada = _cenario.Chamadas.Chamar(_cenario.PublicarVersao(fimDoFormulario: fimDoFormulario));
        _cenario.ConvocarComParecer(chamada);
        _cenario.Chamadas.Agora = FimDoEnvio.AddDays(1);

        Codigos(await _cenario.RecusasAsync(_cenario.Pedido(chamada))).Should().Equal(ResultadoDaChamadaErrorCodes.EnvioEmAberto);
        _cenario.Chamadas.Agora = fimDoFormulario.AddSeconds(1);
        (await _cenario.PublicarAsync(_cenario.Pedido(chamada))).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Um convocado sem banca impede a publicação dos demais")]
    public async Task Publicar_ConvocadoSemBanca_Recusa()
    {
        ChamadaPublicadaView chamada = _cenario.Chamadas.Chamar(_cenario.PublicarVersao());
        _cenario.ConvocarComParecer(chamada);
        _cenario.ConvocarSemBanca(chamada);

        Codigos(await _cenario.RecusasAsync(_cenario.Pedido(chamada))).Should().Equal(ResultadoDaChamadaErrorCodes.EncaminhamentoPendente);
    }

    [Fact(DisplayName = "Uma avaliação sem parecer que valha impede a publicação das demais")]
    public async Task Publicar_AvaliacaoSemParecer_Recusa()
    {
        ChamadaPublicadaView chamada = _cenario.Chamadas.Chamar(_cenario.PublicarVersao());
        _cenario.ConvocarComParecer(chamada);
        _cenario.ConvocarNaBanca(chamada);

        Codigos(await _cenario.RecusasAsync(_cenario.Pedido(chamada))).Should().Equal(ResultadoDaChamadaErrorCodes.AvaliacaoPendente);
    }

    [Fact(DisplayName = "O calendário que não cobre o prazo recusa com o texto da chamada, e nada se grava")]
    public async Task Publicar_CalendarioSemCobertura_RecusaComOTextoDaChamada()
    {
        ChamadaPublicadaView chamada = _cenario.Chamadas.Chamar(_cenario.PublicarVersao(fimDoCalendario: SemCobertura));
        _cenario.ConvocarComParecer(chamada);

        (await _cenario.RecusasAsync(_cenario.Pedido(chamada))).Should().Equal(new FieldError(null, ResultadoDaChamadaErrors.CalendarioSemCobertura()));
        _cenario.PrazosGravados.Should().BeEmpty();
        _cenario.ResultadosGravados.Should().BeEmpty();
    }

    [Theory(DisplayName = "Sem dizer quem assina, o resultado não é publicado, mesmo com tudo concluído")]
    [InlineData(null)]
    [InlineData("  ")]
    public async Task Publicar_SemAssinante_Recusa(string? assinante)
    {
        ChamadaPublicadaView chamada = _cenario.Chamadas.Chamar(_cenario.PublicarVersao());
        _cenario.ConvocarComParecer(chamada);

        (await _cenario.RecusasAsync(_cenario.Pedido(chamada) with { Assinante = assinante }))
            .Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(("assinante", CodigosDeValidacao.Obrigatorio));
    }

    [Fact(DisplayName = "O tipo de ato que não vigora no dia da publicação é recusado")]
    public async Task Publicar_TipoNaoVigente_Recusa()
    {
        ChamadaPublicadaView chamada = _cenario.Chamadas.Chamar(_cenario.PublicarVersao());
        _cenario.ConvocarComParecer(chamada);
        _cenario.TipoVigente(vigente: false);

        IReadOnlyList<FieldError> recusas = await _cenario.RecusasAsync(_cenario.Pedido(chamada));

        recusas.Should().ContainSingle();
        (await ImpedimentosDaConferenciaAsync(chamada)).Should().Equal(Codigos(recusas));
    }

    [Fact(DisplayName = "A conferência mostra o já publicado como o único impedimento, o mesmo da publicação, e não abre prazo")]
    public async Task Conferencia_JaPublicadoNaChamada_MostraSoEsse()
    {
        ChamadaPublicadaView chamada = _cenario.Chamadas.Chamar(_cenario.PublicarVersao(fimDoCalendario: SemCobertura));
        _cenario.ConvocarSemBanca(chamada);
        _cenario.Chamadas.PublicarResultado(_cenario.Habilitacao, chamada);
        _cenario.TipoVigente(vigente: false);

        ConferenciaDoResultadoPreliminarDto conferencia = await ConferirAsync(chamada);

        conferencia.PrazoPrevisto.Should().BeNull();
        conferencia.Impedimentos.Select(static impedimento => impedimento.Codigo)
            .Should().Equal(Codigos(await _cenario.RecusasAsync(_cenario.Pedido(chamada))))
            .And.Equal(AtoDoProcessoErrorCodes.ProdutoJaPublicado);
    }

    [Fact(DisplayName = "Todas as recusas saem juntas: primeiro o que falta para o resultado, depois o que há de errado no pedido")]
    public async Task Publicar_TodasAsCausas_NaOrdemEmQueSeResolvem()
    {
        ChamadaPublicadaView chamada = _cenario.Chamadas.Chamar(_cenario.PublicarVersao(fimDoCalendario: SemCobertura));
        _cenario.ConvocarSemBanca(chamada);
        _cenario.ConvocarNaBanca(chamada);

        IReadOnlyList<FieldError> recusas = await _cenario.RecusasAsync(PedidoComErros(chamada));

        recusas.Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            (null, ResultadoDaChamadaErrorCodes.EncaminhamentoPendente), (null, ResultadoDaChamadaErrorCodes.AvaliacaoPendente),
            ("dataDoAto", CodigosDeValidacao.Obrigatorio), ("assinante", CodigosDeValidacao.Obrigatorio),
            (null, ContagemDoPrazoDeRecursoErrorCodes.CalendarioSemCobertura),
            ("documentoPrincipalId", AtoDoProcessoErrorCodes.DocumentoNaoEncontrado),
            ("politicaDeDivulgacaoConfirmada", AtoDoProcessoErrorCodes.PoliticaDeDivulgacaoNaoConfirmada));
    }

    [Fact(DisplayName = "Sem reconhecer o fuso da instituição, a falha sai sozinha")]
    public async Task Publicar_FusoNaoReconhecido_FalhaSozinha()
    {
        ChamadaPublicadaView chamada = _cenario.Chamadas.Chamar(_cenario.PublicarVersao());
        DomainError erro = new("ProcessoSeletivo.FusoInstitucionalNaoReconhecido", "O fuso da instituição não foi reconhecido.");
        _cenario.Chamadas.Fusos.Resolver().Returns(Result<TimeZoneInfo>.Failure(erro));

        (await _cenario.RecusasAsync(_cenario.Pedido(chamada) with { DocumentoPrincipalId = null })).Should().ContainSingle()
            .Which.Error.Should().Be(erro);
    }

    private async Task<ConferenciaDoResultadoPreliminarDto> ConferirAsync(ChamadaPublicadaView chamada) => (await _cenario.Chamadas.Conferencia()
        .ObterAsync(new(_cenario.ProcessoId, _cenario.Habilitacao.Id, chamada.ChamadaId, _cenario.ProdutoId), CancellationToken.None)).Value!;

    private async Task<IEnumerable<string>> ImpedimentosDaConferenciaAsync(ChamadaPublicadaView chamada) =>
        (await ConferirAsync(chamada)).Impedimentos.Select(static impedimento => impedimento.Codigo);

    private PublicarResultadoPreliminarDaChamadaCommand PedidoComErros(ChamadaPublicadaView chamada) => _cenario.Pedido(chamada) with
    {
        Assinante = null,
        DataDoAto = null,
        DocumentoPrincipalId = Guid.CreateVersion7(),
        PoliticaDeDivulgacaoConfirmada = false,
    };

    private static IEnumerable<string> Codigos(IReadOnlyList<FieldError> recusas) => recusas.Select(static recusa => recusa.Error.Code);
}
