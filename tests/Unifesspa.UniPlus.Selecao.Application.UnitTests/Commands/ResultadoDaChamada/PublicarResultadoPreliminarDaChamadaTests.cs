namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ResultadoDaChamada;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada.CenarioDoResultadoDaChamada;

/// <summary>Quem publica o resultado de uma chamada e o que a publicação grava.</summary>
public sealed class PublicarResultadoPreliminarDaChamadaTests
{
    private readonly CenarioDaPublicacaoDoResultadoDaChamada _cenario = new();

    [Fact(DisplayName = "A publicação grava juntos o ato, o prazo de recurso e o parecer de cada avaliação")]
    public async Task Publicar_TudoConcluido_GravaAtoPrazoEResultados()
    {
        VersaoConfiguracao versao = _cenario.PublicarVersao();
        ChamadaPublicadaView chamada = _cenario.Chamadas.Chamar(versao);
        _cenario.ConvocarComParecer(chamada);
        _cenario.ConvocarComParecer(chamada);

        Result<AtoPublicadoDto> resposta = await _cenario.PublicarAsync(_cenario.Pedido(chamada));

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        await _cenario.UnitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        AtoDoProcesso ato = _cenario.AtosGravados.Should().ContainSingle().Subject;
        ato.Id.Should().Be(resposta.Value!.AtoId);
        ConferirAto(ato, chamada);
        ConferirPrazoEResultados(ato.Id, versao.Id);
    }

    [Fact]
    public async Task Publicar_ComFaltaVigente_GravaResultadoComPresenca()
    {
        ChamadaPublicadaView chamada = _cenario.Chamadas.Chamar(_cenario.PublicarVersao());
        _cenario.ConvocarNaBanca(chamada);
        Guid presencaId = Guid.CreateVersion7();
        _cenario.Chamadas.Agenda.ListarFaltasVigentesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(pedido => [new FaltaVigente(pedido.Arg<IReadOnlyCollection<Guid>>().Single(), presencaId, null)]);

        Result<AtoPublicadoDto> resposta = await _cenario.PublicarAsync(_cenario.Pedido(chamada));

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        ResultadoDaAvaliacao resultado = _cenario.ResultadosGravados.Should().ContainSingle().Subject;
        resultado.Origem.Should().Be(OrigemDoResultadoDaAvaliacao.Falta);
        resultado.PresencaId.Should().Be(presencaId);
    }

    [Fact(DisplayName = "Quem não concluiu o envio não impede a publicação, que grava a falta de envio junto dos pareceres")]
    public async Task Publicar_ComQuemNaoConcluiuOEnvio_GravaAFaltaDeEnvio()
    {
        const string outroFormulario = "FORMULARIO_SOCIOECONOMICO";
        ChamadaPublicadaView chamada = _cenario.Chamadas.Chamar(_cenario.PublicarVersao(outroFormulario: outroFormulario));
        ConvocacaoView concluiu = _cenario.ConvocarComParecer(chamada);
        _cenario.Chamadas.Enviar(concluiu.InscricaoId, concluiu.Id, outroFormulario);
        ConvocacaoView enviouParte = _cenario.ConvocarSemBanca(chamada);
        ConvocacaoView semNada = _cenario.Chamadas.Convocar(chamada, modalidade: CenarioDaPublicacaoDoResultadoDaChamada.Modalidade);

        Result<AtoPublicadoDto> resposta = await _cenario.PublicarAsync(_cenario.Pedido(chamada));

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        ConferirUmParecerEAFaltaDeEnvioDe(enviouParte, semNada);
    }

    [Fact(DisplayName = "O envio em outra convocação não conclui o desta: a pessoa sai com a falta de envio, sem impedir a publicação")]
    public async Task Publicar_EnvioEmOutraConvocacao_GravaAFaltaDeEnvio()
    {
        ChamadaPublicadaView chamada = _cenario.Chamadas.Chamar(_cenario.PublicarVersao());
        _cenario.ConvocarComParecer(chamada);
        ConvocacaoView emOutra = _cenario.Chamadas.Convocar(chamada, modalidade: CenarioDaPublicacaoDoResultadoDaChamada.Modalidade);
        _cenario.Chamadas.Enviar(emOutra.InscricaoId, Guid.CreateVersion7());

        Result<AtoPublicadoDto> resposta = await _cenario.PublicarAsync(_cenario.Pedido(chamada));

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        ConferirUmParecerEAFaltaDeEnvioDe(emOutra);
    }

    [Fact(DisplayName = "Com o envio prorrogado ainda aberto, ninguém é dado como sem envio e nada se publica")]
    public async Task Publicar_EnvioProrrogadoAberto_Recusa()
    {
        ChamadaPublicadaView chamada = _cenario.Chamadas.Chamar(_cenario.PublicarVersao());
        ChamadaPublicadaView prorrogada = chamada with { FimDoEnvio = _cenario.Chamadas.Agora.AddDays(1) };
        _cenario.Chamadas.Substituir(chamada, prorrogada);
        _cenario.Chamadas.Convocar(prorrogada, modalidade: CenarioDaPublicacaoDoResultadoDaChamada.Modalidade);

        IReadOnlyList<FieldError> recusas = await _cenario.RecusasAsync(_cenario.Pedido(prorrogada));

        recusas.Should().ContainSingle().Which.Error.Code.Should().Be(ResultadoDaChamadaErrorCodes.EnvioEmAberto);
        _cenario.ResultadosGravados.Should().BeEmpty();
    }

    private static void ConferirAto(AtoDoProcesso ato, ChamadaPublicadaView chamada)
    {
        ato.Assinante.Should().Be(CenarioDaPublicacaoDoResultadoDaChamada.Assinante);
        ato.CicloDaPublicacao.Should().Be(PublicacaoDoItemDoEdital.PrimeiroCiclo);
        ato.PublicacaoComContexto!.Contexto.Should().Be(new ContextoDaPublicacao(chamada.ChamadaId, chamada.VersaoConfiguracaoId));
    }

    private void ConferirUmParecerEAFaltaDeEnvioDe(params ConvocacaoView[] semEnvio)
    {
        _cenario.ResultadosGravados.Where(static resultado => resultado.Origem == OrigemDoResultadoDaAvaliacao.Parecer)
            .Should().ContainSingle();
        _cenario.ResultadosGravados.Where(static resultado => resultado.Origem == OrigemDoResultadoDaAvaliacao.SemEnvio)
            .Select(static resultado => (resultado.ConvocacaoId, resultado.InscricaoId)).Should().BeEquivalentTo(
                semEnvio.Select(static convocado => ((Guid?)convocado.Id, (Guid?)convocado.InscricaoId)));
    }

    private void ConferirPrazoEResultados(Guid atoId, Guid versaoId)
    {
        PrazoDeRecurso prazo = _cenario.PrazosGravados.Should().ContainSingle().Subject;
        (prazo.AtoId, prazo.VersaoConfiguracaoId, prazo.InicioDaAdmissao).Should().Be((atoId, versaoId, _cenario.Chamadas.Agora));
        _cenario.ResultadosGravados.Should().HaveCount(2).And.OnlyContain(resultado =>
            resultado.AtoId == atoId && resultado.Origem == OrigemDoResultadoDaAvaliacao.Parecer);
        _cenario.ResultadosGravados.Select(static resultado => resultado.ParecerId).Should().OnlyHaveUniqueItems();
    }

    [Fact(DisplayName = "Depois da retificação, valem o item e o prazo da versão da chamada, e o ato sai pela unidade que conduz a fase hoje")]
    public async Task Publicar_DepoisDaRetificacao_SeparaOAcessoDasRegras()
    {
        VersaoConfiguracao fixada = _cenario.PublicarVersao();
        ChamadaPublicadaView chamada = _cenario.Chamadas.Chamar(fixada);
        _cenario.ConvocarComParecer(chamada);
        FaseCronograma retificada = _cenario.RetificarParaAUnidade(UnidadesDeTeste.Ceps);

        Result<AtoPublicadoDto> comOIdNovo = await _cenario.PublicarAsync(_cenario.Pedido(chamada, retificada.Produtos.Single().Id));
        Result<AtoPublicadoDto> comOIdDaChamada = await _cenario.PublicarAsync(_cenario.Pedido(chamada));

        comOIdNovo.Error.Should().Be(ResultadoDaChamadaErrors.NaoEncontrado());
        comOIdDaChamada.IsSuccess.Should().BeTrue(comOIdDaChamada.Error?.Message);
        _cenario.PrazosGravados.Should().ContainSingle().Which.VersaoConfiguracaoId.Should().Be(fixada.Id);
        _cenario.AtosNoRegistroCentral.Should().ContainSingle().Which.Orgao.Should().Be("CEPS");
    }

    [Theory(DisplayName = "Sem permissão, ou com a fase, a chamada ou o resultado que não existe, a recusa é a mesma, antes de ler o pedido")]
    [InlineData("permissao")]
    [InlineData("fase")]
    [InlineData("chamada")]
    [InlineData("produto")]
    public async Task Enviar_ForaDoAlcance_MesmaRecusa(string caso)
    {
        ChamadaPublicadaView chamada = _cenario.Chamadas.Chamar(_cenario.PublicarVersao());
        PublicarResultadoPreliminarDaChamadaCommand pedido = _cenario.Pedido(chamada);
        if (caso == "permissao") _cenario.PermitirNaUnidade(UnidadesDeTeste.Ceps);
        if (caso == "fase") _cenario.FasesVigentes();
        if (caso == "chamada") pedido = pedido with { ChamadaId = Guid.CreateVersion7() };
        if (caso == "produto") pedido = pedido with { ProdutoId = Guid.CreateVersion7() };

        (Result<AtoPublicadoDto> resposta, IEnumerable<object> eventos) = await _cenario.EnviarAsync(pedido);

        resposta.Errors.Should().ContainSingle().Which.Error.Should().Be(ResultadoDaChamadaErrors.NaoEncontrado());
        eventos.Should().BeEmpty();
        await _cenario.Divulgados.DidNotReceiveWithAnyArgs().ObterParaMutacaoAsync(default, default);
        await _cenario.Chamadas.Convocacoes.DidNotReceiveWithAnyArgs().DaChamadaAsync(default, default);
    }

    [Fact(DisplayName = "O acesso é decidido depois do bloqueio do processo: quem perdeu a permissão na espera não publica")]
    public async Task Enviar_PermissaoRetiradaNaEspera_Recusa()
    {
        ChamadaPublicadaView chamada = _cenario.Chamadas.Chamar(_cenario.PublicarVersao());
        _cenario.ConvocarComParecer(chamada);
        _cenario.Chamadas.Processos.When(processos => processos.TravarAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()))
            .Do(_ => _cenario.PermitirNaUnidade(UnidadesDeTeste.Ceps));

        (Result<AtoPublicadoDto> resposta, _) = await _cenario.EnviarAsync(_cenario.Pedido(chamada));

        resposta.Error.Should().Be(ResultadoDaChamadaErrors.NaoEncontrado());
        _cenario.AtosGravados.Should().BeEmpty();
    }

    [Fact(DisplayName = "Quem está inscrito no processo recebe a recusa do impedimento, e não a do resultado que não existe")]
    public async Task Enviar_PessoaImpedida_RecusaDoImpedimento()
    {
        ChamadaPublicadaView chamada = _cenario.Chamadas.Chamar(_cenario.PublicarVersao());
        _cenario.ImpedirPorInscricao();

        (Result<AtoPublicadoDto> resposta, _) = await _cenario.EnviarAsync(_cenario.Pedido(chamada));

        resposta.Error!.Code.Should().NotBe(ResultadoDaChamadaErrorCodes.NaoEncontrado);
        _cenario.AtosGravados.Should().BeEmpty();
    }

    [Fact(DisplayName = "A versão da chamada que não pode ser lida é falha do sistema, e nunca resultado não encontrado")]
    public async Task Enviar_VersaoIlegivel_Falha()
    {
        VersaoConfiguracao versao = _cenario.PublicarVersao();
        ChamadaPublicadaView chamada = _cenario.Chamadas.Chamar(versao);
        _cenario.Chamadas.TornarIlegivel(versao);

        await FluentActions.Awaiting(() => _cenario.EnviarAsync(_cenario.Pedido(chamada))).Should().ThrowAsync<InvalidOperationException>();
    }
}
