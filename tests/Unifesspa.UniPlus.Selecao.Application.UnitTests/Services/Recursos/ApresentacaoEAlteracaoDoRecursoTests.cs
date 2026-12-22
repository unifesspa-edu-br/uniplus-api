namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

public sealed class ApresentacaoEAlteracaoDoRecursoTests
{
    private const string OutroTexto = "Peço também a revisão do peso da prova de matemática.";

    [Fact(DisplayName = "O recurso completo dentro do prazo é gravado e devolve o recibo da versão 1")]
    public async Task Apresentar_Completo_DevolveORecibo()
    {
        CenarioDoRecurso cenario = new();

        Result<RecursoRecebidoDto> resposta = await cenario.Apresentar(CenarioDoRecurso.Pedido());

        resposta.Errors.Should().BeEmpty();
        resposta.Value!.Criado.Should().BeTrue();
        resposta.Value.Recibo.Should().Match<ReciboDoRecursoDto>(r =>
            r.Versao == 1 && r.NumeroInscricao == "000001" && r.PrazoDeRecursoId == cenario.Prazo.Id && r.CodigoDeVerificacao.Length == 64);
        await cenario.UnidadeDeTrabalho.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O reenvio igual devolve o mesmo recibo, mesmo depois do fim do prazo")]
    public async Task Apresentar_ReenvioIgualDepoisDoPrazo_DevolveOMesmoRecibo()
    {
        CenarioDoRecurso cenario = new();
        Result<RecursoRecebidoDto> primeira = await cenario.Apresentar(CenarioDoRecurso.Pedido());
        cenario.Relogio.SetUtcNow(CenarioDoRecurso.Fim.AddHours(1));

        Result<RecursoRecebidoDto> segunda = await cenario.Apresentar(CenarioDoRecurso.Pedido());

        segunda.Value!.Criado.Should().BeFalse();
        segunda.Value.Recibo.Should().Be(primeira.Value!.Recibo);
    }

    [Fact(DisplayName = "Outro conteúdo pela apresentação é recusado, e o recurso gravado não muda")]
    public async Task Apresentar_OutroConteudo_RecusaComoJaApresentado()
    {
        CenarioDoRecurso cenario = new();
        await cenario.Apresentar(CenarioDoRecurso.Pedido());

        Result<RecursoRecebidoDto> resposta = await cenario.Apresentar(CenarioDoRecurso.Pedido(OutroTexto));

        resposta.Error!.Code.Should().Be(RecursoErrorCodes.JaApresentado);
        (await Atual(cenario)).Versao.Should().Be(1);
    }

    [Fact(DisplayName = "Prazo, decisão, justificativa e termo com problema saem todos na mesma resposta")]
    public async Task Apresentar_ComVariosProblemas_MostraTodos()
    {
        CenarioDoRecurso cenario = new();
        cenario.Relogio.SetUtcNow(CenarioDoRecurso.Fim);
        DecisaoContestadaDto deOutraFase = CenarioDoRecurso.Classificacao with { TipoFaseOrigemId = Guid.CreateVersion7() };

        Result<RecursoRecebidoDto> resposta = await cenario.Apresentar(CenarioDoRecurso.Pedido(texto: null, aceita: false, deOutraFase));

        resposta.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            (null, RecursoErrorCodes.ForaDoPrazo),
            ("decisoes[0]", RecursoErrorCodes.DecisaoNaoContestavel),
            (CenarioDoRecurso.Justificativa, InscricaoErrorCodes.ItemObrigatorioAusente),
            ($"{CenarioDoRecurso.Formulario}:CIENCIA_RECURSO_ADMINISTRATIVO", InscricaoErrorCodes.TermoNaoAceito));
        await cenario.UnidadeDeTrabalho.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A decisão sem fase nem etapa é recusada na posição dela")]
    public async Task Apresentar_DecisaoSemLugar_Recusa()
    {
        CenarioDoRecurso cenario = new();
        DecisaoContestadaDto semLugar = CenarioDoRecurso.Classificacao with { TipoFaseOrigemId = null };

        Result<RecursoRecebidoDto> resposta = await cenario.Apresentar(CenarioDoRecurso.Pedido(decisoes: [CenarioDoRecurso.Classificacao, semLugar]));

        resposta.Errors.Should().ContainSingle().Which.Should().Match<FieldError>(e =>
            e.Field == "decisoes[1]" && e.Error.Code == RecursoErrorCodes.DecisaoNaoContestavel);
    }

    [Fact(DisplayName = "Quem não enviou a inscrição não participou do resultado")]
    public async Task Apresentar_InscricaoNaoEnviada_Recusa()
    {
        Result<RecursoRecebidoDto> resposta = await new CenarioDoRecurso(enviada: false).Apresentar(CenarioDoRecurso.Pedido());

        resposta.Error!.Code.Should().Be(RecursoErrorCodes.NaoParticipouDoResultado);
    }

    [Theory(DisplayName = "Nos editais publicados, só dá para recorrer da classificação depois que a homologação das inscrições sai")]
    [InlineData(CenarioDoRecurso.Psr)]
    [InlineData(CenarioDoRecurso.Medicina)]
    public async Task Apresentar_EditalPublicado_DependeDaSaidaDaHomologacao(string edital)
    {
        CenarioDoRecurso comoPublicado = new(comHomologacao: true, edital: edital);
        CenarioDoRecurso semHomologacao = new(edital: edital);

        (await comoPublicado.Apresentar(CenarioDoRecurso.Pedido())).Errors.Should().ContainSingle().Which.Error.Code.Should().Be(RecursoErrorCodes.ResultadoAindaNaoDisponivel);
        (await semHomologacao.Apresentar(CenarioDoRecurso.Pedido())).Errors.Should().BeEmpty();
        comoPublicado.AvisoAntesDePublicar.Should().Be(RecursoContraOsItensPrevistos.NinguemConseguiraRecorrer);
        semHomologacao.AvisoAntesDePublicar.Should().BeNull();
    }

    [Fact(DisplayName = "O prazo de outro processo não é encontrado")]
    public async Task Apresentar_PrazoDesconhecido_NaoEncontra()
    {
        Result<RecursoRecebidoDto> resposta = await new CenarioDoRecurso().Apresentar(CenarioDoRecurso.Pedido(), Guid.CreateVersion7());

        resposta.Error!.Code.Should().Be(RecursoErrorCodes.PrazoNaoEncontrado);
    }

    [Fact(DisplayName = "A alteração com a marca da última versão cria a versão 2 e mantém a primeira")]
    public async Task Alterar_ComAMarcaAtual_CriaAVersaoSeguinte()
    {
        CenarioDoRecurso cenario = new();
        await cenario.Apresentar(CenarioDoRecurso.Pedido());

        Result<RecursoRecebidoDto> resposta = await cenario.Alterar(CenarioDoRecurso.Pedido(OutroTexto), "\"1\"");

        resposta.Value!.Recibo.Versao.Should().Be(2);
        RecursoDto atual = await Atual(cenario);
        atual.ETag.Should().Be("\"2\"");
        atual.Respostas[CenarioDoRecurso.Justificativa].GetString().Should().Be(OutroTexto);
        Result<IReadOnlyList<VersaoDoRecursoDto>> versoes = await ListarVersoesDoRecursoQueryHandler.Handle(
            new(CenarioDoRecurso.ProcessoId, cenario.Prazo.Id), cenario.Consulta, CancellationToken.None);
        versoes.Value!.Select(static v => (v.Versao, v.Vale)).Should().Equal((1, false), (2, true));
    }

    [Theory(DisplayName = "A alteração sem a marca, ou com a de outra versão, é recusada")]
    [InlineData(null, RecursoErrorCodes.PrecondicaoRequerida)]
    [InlineData("\"7\"", RecursoErrorCodes.PrecondicaoFalhou)]
    public async Task Alterar_SemAMarcaAtual_Recusa(string? etag, string codigo)
    {
        CenarioDoRecurso cenario = new();
        await cenario.Apresentar(CenarioDoRecurso.Pedido());

        (await cenario.Alterar(CenarioDoRecurso.Pedido(OutroTexto), etag)).Error!.Code.Should().Be(codigo);
    }

    [Fact(DisplayName = "Quem perdeu a resposta reenvia a alteração com a marca antiga e recebe o recibo dela")]
    public async Task Alterar_ReenvioIgualComAMarcaAnterior_DevolveORecibo()
    {
        CenarioDoRecurso cenario = new();
        await cenario.Apresentar(CenarioDoRecurso.Pedido());
        Result<RecursoRecebidoDto> primeira = await cenario.Alterar(CenarioDoRecurso.Pedido(OutroTexto), "\"1\"");
        cenario.Relogio.SetUtcNow(CenarioDoRecurso.Fim.AddMinutes(5));

        Result<RecursoRecebidoDto> segunda = await cenario.Alterar(CenarioDoRecurso.Pedido(OutroTexto), "\"1\"");

        segunda.Value!.Recibo.Should().Be(primeira.Value!.Recibo);
    }

    [Fact(DisplayName = "Depois do fim do prazo a alteração é recusada e vale a última versão enviada")]
    public async Task Alterar_DepoisDoPrazo_Recusa()
    {
        CenarioDoRecurso cenario = new();
        await cenario.Apresentar(CenarioDoRecurso.Pedido());
        cenario.Relogio.SetUtcNow(CenarioDoRecurso.Fim);

        Result<RecursoRecebidoDto> resposta = await cenario.Alterar(CenarioDoRecurso.Pedido(OutroTexto), "\"1\"");

        resposta.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(RecursoErrorCodes.ForaDoPrazo);
        (await Atual(cenario)).PodeAlterar.Should().BeFalse();
    }

    [Fact(DisplayName = "Não se altera o recurso que não foi apresentado")]
    public async Task Alterar_SemRecurso_NaoEncontra() =>
        (await new CenarioDoRecurso().Alterar(CenarioDoRecurso.Pedido(), "\"1\"")).Error!.Code.Should().Be(RecursoErrorCodes.NaoApresentado);

    private static async Task<RecursoDto> Atual(CenarioDoRecurso cenario) => (await ObterRecursoQueryHandler.Handle(
        new(CenarioDoRecurso.ProcessoId, cenario.Prazo.Id), cenario.Consulta, cenario.Relogio, CancellationToken.None)).Value!;
}
