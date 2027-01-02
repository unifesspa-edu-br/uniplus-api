namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.DadoDeFaseRecusadaDeTeste;

/// <summary>
/// A fase recusada deixa de fora o formulário ligado a ela, sem recusa própria. O dado pedido só nesse formulário não é acusado de faltar
/// no processo por quem o usa, e as recusas verdadeiras continuam saindo na mesma resposta, iguais na análise e no envio.
/// </summary>
public sealed class DadosDeFormularioDeFaseRecusadaTests
{
    private const string Dado = FotoERgReunidosDeTeste.Membro;
    private const string CampoComprovado = "/documentosExigidos/exigencias/1/dadosComprovados/0";
    private const string CampoDaCondicao = "/documentosExigidos/exigencias/1/condicoes/0/0/codigoDoDado";
    private const string CampoDoCalculo = "/coleta/calculosDosDados/0/regras/0/quando/0";

    [Theory(DisplayName = "Só a fase é recusada quando o dado usado é pedido só no formulário dela")]
    [InlineData(UsoDoDado.DocumentoComprova, false)]
    [InlineData(UsoDoDado.DocumentoComprova, true)]
    [InlineData(UsoDoDado.CalculoCita, false)]
    [InlineData(UsoDoDado.CondicaoCita, false)]
    public async Task FaseRecusada_DadoPedidoSoNoFormularioDela_RecusaSoAFase(UsoDoDado uso, bool emGrupo)
    {
        CenarioDasExigenciasNaRetificacao cenario = Cenario(uso, Dado, emGrupo);
        JsonObject enviado = Enviado(cenario, uso, Dado, faseRecusada: true, emGrupo);

        await ConferirAsync(cenario, enviado, DaFase(enviado));
    }

    [Fact(DisplayName = "Só a fase é recusada quando o catálogo situa o dado citado pela condição na própria fase recusada")]
    public async Task FaseRecusada_CatalogoSituaODadoNela_RecusaSoAFase()
    {
        CenarioDasExigenciasNaRetificacao cenario = Cenario(UsoDoDado.CondicaoCita, Dado, faseDoDadoNoCatalogo: FotoERgReunidosDeTeste.TipoDaFaseRecusada);
        JsonObject enviado = Enviado(cenario, UsoDoDado.CondicaoCita, Dado, faseRecusada: true);

        await ConferirAsync(cenario, enviado, DaFase(enviado));
    }

    [Theory(DisplayName = "O mesmo documento com a fase correta não tem recusa")]
    [InlineData(UsoDoDado.DocumentoComprova, false)]
    [InlineData(UsoDoDado.DocumentoComprova, true)]
    [InlineData(UsoDoDado.CalculoCita, false)]
    [InlineData(UsoDoDado.CondicaoCita, false)]
    public async Task FaseCorreta_DadoPedidoNoFormularioDela_NaoTemRecusa(UsoDoDado uso, bool emGrupo)
    {
        CenarioDasExigenciasNaRetificacao cenario = Cenario(uso, Dado, emGrupo);

        await ConferirAsync(cenario, Enviado(cenario, uso, Dado, faseRecusada: false, emGrupo));
    }

    [Theory(DisplayName = "O dado que nenhum formulário enviado pede continua recusado junto com a fase")]
    [InlineData(UsoDoDado.DocumentoComprova, CampoComprovado, DocumentoExigido.DadoComprovadoForaDoProcesso)]
    [InlineData(UsoDoDado.CalculoCita, CampoDoCalculo, DadoColetadoErrorCodes.PrecondicaoCitaDadoNaoColetado)]
    [InlineData(UsoDoDado.CondicaoCita, CampoDaCondicao, DocumentoExigidoErrorCodes.DadoNaoColetadoPeloProcesso)]
    public async Task FaseRecusada_DadoQueNinguemPede_RecusaAFaseEODado(UsoDoDado uso, string campo, string codigo)
    {
        CenarioDasExigenciasNaRetificacao cenario = Cenario(uso, DadoQueNinguemPede);
        JsonObject enviado = Enviado(cenario, uso, DadoQueNinguemPede, faseRecusada: true);

        await ConferirAsync(cenario, enviado, DaFase(enviado), (campo, codigo));
    }

    [Theory(DisplayName = "O campo de grupo citado por cálculo ou por condição sem repetição continua recusado, com a fase correta ou recusada")]
    [InlineData(UsoDoDado.CalculoCita, true, CampoDoCalculo, DadoColetadoErrorCodes.PrecondicaoCitaDadoNaoColetado)]
    [InlineData(UsoDoDado.CalculoCita, false, CampoDoCalculo, DadoColetadoErrorCodes.PrecondicaoCitaDadoNaoColetado)]
    [InlineData(UsoDoDado.CondicaoCita, true, CampoDaCondicao, DocumentoExigidoErrorCodes.DadoDeMembroForaDaRepeticao)]
    [InlineData(UsoDoDado.CondicaoCita, false, CampoDaCondicao, DocumentoExigidoErrorCodes.DadoDeMembroForaDaRepeticao)]
    public async Task CampoDeGrupoUsadoForaDaRepeticao_ContinuaRecusado(UsoDoDado uso, bool faseRecusada, string campo, string codigo)
    {
        CenarioDasExigenciasNaRetificacao cenario = Cenario(uso, Dado, emGrupo: true);
        JsonObject enviado = Enviado(cenario, uso, Dado, faseRecusada, emGrupo: true);

        await ConferirAsync(cenario, enviado, [.. faseRecusada ? [DaFase(enviado)] : Array.Empty<(string?, string)>(), (campo, codigo)]);
    }

    [Fact(DisplayName = "Só a fase é recusada quando a condição cita o campo do grupo por que a exigência se repete")]
    public async Task FaseRecusada_CondicaoDeExigenciaQueRepetePeloGrupo_RecusaSoAFase()
    {
        CenarioDasExigenciasNaRetificacao cenario = Cenario(UsoDoDado.CondicaoCita, Dado, emGrupo: true);
        JsonObject enviado = Enviado(cenario, UsoDoDado.CondicaoCita, Dado, faseRecusada: true, emGrupo: true);
        enviado["documentosExigidos"]!["regrasDeComprovacao"]!.AsArray()[^1]!["grupoDoFormularioParaRepeticao"] = FotoERgReunidosDeTeste.Grupo;

        await ConferirAsync(cenario, enviado, DaFase(enviado));
    }

    [Fact(DisplayName = "As três recusas do dado que ninguém pede saem juntas com a da fase")]
    public async Task FaseRecusada_TresUsosDoDadoQueNinguemPede_DevolveTodasAsRecusas()
    {
        CenarioDasExigenciasNaRetificacao cenario = Cenario(UsoDoDado.CalculoCita, DadoQueNinguemPede);
        JsonObject enviado = Enviado(cenario, UsoDoDado.CondicaoCita, DadoQueNinguemPede, faseRecusada: true);
        enviado["documentosExigidos"]!["exigencias"]![1]!["dadosComprovados"] = new JsonArray(DadoQueNinguemPede);

        await ConferirAsync(cenario, enviado, DaFase(enviado),
            (CampoComprovado, DocumentoExigido.DadoComprovadoForaDoProcesso),
            (CampoDoCalculo, DadoColetadoErrorCodes.PrecondicaoCitaDadoNaoColetado),
            (CampoDaCondicao, DocumentoExigidoErrorCodes.DadoNaoColetadoPeloProcesso));
    }

    private static async Task ConferirAsync(CenarioDasExigenciasNaRetificacao cenario, JsonObject enviado, params (string?, string)[] esperadas)
    {
        AnaliseDaRetificacaoDto analise = await cenario.AnalisarAsync(enviado);
        Result envio = await cenario.RetificarAsync(enviado);

        analise.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(esperadas);
        envio.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(esperadas);
    }

    private static (string?, string) DaFase(JsonObject enviado) =>
        ($"/cronograma/fases/{enviado["cronograma"]!["fases"]!.AsArray().Count - 1}/tipoFaseCodigo", FaseCronogramaErrorCodes.TipoFaseNaoEncontrado);
}
