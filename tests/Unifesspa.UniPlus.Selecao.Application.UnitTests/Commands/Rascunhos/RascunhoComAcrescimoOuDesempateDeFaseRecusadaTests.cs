namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Rascunhos;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.DadoDeFaseRecusadaDeTeste;

/// <summary>
/// No processo novo, o dado que decide o acréscimo na nota e o do critério de desempate, pedidos só no formulário de uma fase recusada,
/// não são acusados de faltar. O dado que nenhum formulário pede e o campo de grupo continuam recusados na mesma resposta.
/// </summary>
public sealed class RascunhoComAcrescimoOuDesempateDeFaseRecusadaTests
{
    private const string Dado = FotoERgReunidosDeTeste.Membro;
    private const string CampoDoDesempate = "/classificacao/criteriosDeDesempate/0/parametros/codigoDoDado";
    private const string ItemDoAcrescimo = "fada_dado_de_elegibilidade";

    [Theory(DisplayName = "A publicação do rascunho recusa só a fase quando o dado do acréscimo ou do desempate é pedido só no formulário dela")]
    [InlineData(UsoDoDado.AcrescimoDecide)]
    [InlineData(UsoDoDado.DesempateCita)]
    public async Task FaseRecusada_DadoPedidoSoNoFormularioDela_RecusaSoAFase(UsoDoDado uso)
    {
        JsonObject documento = Documento(uso, Dado, faseRecusada: true);

        (await RecusasAsync(documento, DadoDoCandidato())).Should().Equal(DaFase(documento));
    }

    [Theory(DisplayName = "O mesmo rascunho com a fase correta não tem recusa")]
    [InlineData(UsoDoDado.AcrescimoDecide)]
    [InlineData(UsoDoDado.DesempateCita)]
    public async Task FaseCorreta_NaoTemRecusa(UsoDoDado uso) =>
        (await RecusasAsync(Documento(uso, Dado, faseRecusada: false), DadoDoCandidato())).Should().BeEmpty();

    [Theory(DisplayName = "O dado do acréscimo que nenhum formulário pede e o que é campo de grupo continuam recusados junto com a fase")]
    [InlineData(DadoQueNinguemPede, false, ProcessoSeletivoErrorCodes.DadoElegibilidadeForaDoProcesso)]
    [InlineData(Dado, true, ProcessoSeletivoErrorCodes.DadoElegibilidadeDeMembroDeGrupo)]
    public async Task Acrescimo_DadoQueNaoVale_ContinuaRecusado(string dado, bool emGrupo, string codigo)
    {
        JsonObject documento = Documento(UsoDoDado.AcrescimoDecide, dado, faseRecusada: true, emGrupo);
        DadoCandidatoView pedido = emGrupo ? FotoERgReunidosDeTeste.DadoDeMembro() : DadoDoCandidato();

        (await RecusasAsync(documento, pedido, DadoForaDosFormularios(pedido))).Should().Equal(
            ("/fada", ProcessoSeletivoErrorCodes.ConformidadeInsuficiente), DaFase(documento), (null, codigo));
    }

    [Theory(DisplayName = "O dado do acréscimo pedido só na habilitação, em item ou grupo recusado, não está na inscrição e é recusado junto com ele")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Acrescimo_DadoPedidoSoNaHabilitacao_ContinuaRecusado(bool emGrupo)
    {
        JsonObject documento = Documento(UsoDoDado.AcrescimoDecide, Dado, faseRecusada: false, emGrupo);
        PedirNaHabilitacaoSemRotulo(documento, emGrupo);
        PublicacaoDoRascunhoDeTeste rascunho = new(emGrupo ? FotoERgReunidosDeTeste.DadoDeMembro() : DadoDoCandidato());
        RascunhoDeProcessoSeletivo existente = rascunho.Existe(documento);
        await CadastrarAHabilitacaoAsync(rascunho.Cenario.Rascunho.TiposFase);

        (Result resposta, _) = await rascunho.PublicarAsync(existente);

        resposta.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("/fada", ProcessoSeletivoErrorCodes.ConformidadeInsuficiente),
            (emGrupo ? "/formularios/2/grupos/0/subitens/0/rotulo" : "/formularios/2/itens/0/rotulo", ItemFormularioErrorCodes.RotuloObrigatorio),
            (null, ProcessoSeletivoErrorCodes.DadoElegibilidadeForaDoProcesso));
    }

    private static async Task CadastrarAHabilitacaoAsync(ITipoFaseReader tiposDeFase)
    {
        IReadOnlyList<TipoFaseView> tipos = await tiposDeFase.ListarVivasPorCodigosAsync([], CancellationToken.None);
        TipoFaseView habilitacao = tipos[0] with
        {
            Id = Guid.CreateVersion7(),
            Codigo = "HABILITACAO",
            Nome = "Habilitação",
            AgrupaEtapas = false,
            ColetaInscricao = false,
        };
        tiposDeFase.ListarVivasPorCodigosAsync(default!, default).ReturnsForAnyArgs([.. tipos, habilitacao]);
    }

    private static void PedirNaHabilitacaoSemRotulo(JsonObject documento, bool emGrupo)
    {
        documento["cronograma"]!["fases"]!.AsArray().Add(new JsonObject
        {
            ["chave"] = "habilitacao",
            ["tipoFaseCodigo"] = "HABILITACAO",
            ["unidadeResponsavelCodigo"] = "CEPS",
            ["inicio"] = "2027-03-01T00:00:00-03:00",
            ["fim"] = "2027-03-10T23:59:59-03:00",
        });
        JsonObject formulario = documento["formularios"]!.AsArray()[^1]!.AsObject();
        formulario["faseChave"] = "habilitacao";
        JsonNode pedido = emGrupo ? formulario["grupos"]![0]!["subitens"]![0]! : formulario["itens"]![0]!;
        pedido.AsObject().Remove("rotulo");
    }

    [Theory(DisplayName = "O dado do desempate que nenhum formulário pede e o que é campo de grupo continuam recusados junto com a fase")]
    [InlineData(DadoQueNinguemPede, false)]
    [InlineData(Dado, true)]
    public async Task Desempate_DadoQueNaoVale_ContinuaRecusado(string dado, bool emGrupo)
    {
        JsonObject documento = Documento(UsoDoDado.DesempateCita, dado, faseRecusada: true, emGrupo);
        DadoCandidatoView pedido = emGrupo ? FotoERgReunidosDeTeste.DadoDeMembro() : DadoDoCandidato();

        (await RecusasAsync(documento, pedido, DadoForaDosFormularios(pedido))).Should().Equal(
            DaFase(documento), (CampoDoDesempate, DocumentoExigidoErrorCodes.DadoNaoColetadoPeloProcesso));
    }

    [Theory(DisplayName = "O painel deixa pendente o dado do acréscimo que não foi conferido, e o dá por cumprido com a fase correta")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Painel_DadoDoAcrescimo_SoCumpridoDepoisDeConferido(bool faseRecusada)
    {
        PublicacaoDoRascunhoDeTeste rascunho = new(DadoDoCandidato());
        RascunhoDeProcessoSeletivo existente = rascunho.Existe(Documento(UsoDoDado.AcrescimoDecide, Dado, faseRecusada));

        ConformidadeProcessoSeletivoDto painel = (await rascunho.Cenario.PainelAsync(existente.Id)).Value!.Corpo;

        painel.Itens.Should().ContainSingle(static item => item.Codigo == ItemDoAcrescimo).Which.Ok.Should().Be(!faseRecusada);
    }

    private static JsonObject Documento(UsoDoDado uso, string dado, bool faseRecusada, bool emGrupo = false) =>
        Enviado(Cenario(uso, dado, emGrupo), uso, dado, faseRecusada, emGrupo);

    private static async Task<IEnumerable<(string?, string)>> RecusasAsync(JsonObject documento, params DadoCandidatoView[] dados)
    {
        PublicacaoDoRascunhoDeTeste rascunho = new(dados);
        (Result resposta, _) = await rascunho.PublicarAsync(rascunho.Existe(documento));
        return resposta.Errors.Select(static erro => (erro.Field, erro.Error.Code));
    }

    private static (string?, string) DaFase(JsonObject documento) =>
        ($"/cronograma/fases/{documento["cronograma"]!["fases"]!.AsArray().Count - 1}/tipoFaseCodigo", FaseCronogramaErrorCodes.TipoFaseNaoEncontrado);
}
