namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Rascunhos;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.DadoDeFaseRecusadaDeTeste;

/// <summary>
/// No processo novo, o dado pedido só no formulário de uma fase recusada não é acusado de faltar, e o painel de conformidade deixa
/// pendente o item que não pôde ser conferido.
/// </summary>
public sealed class RascunhoComDadoDeFaseRecusadaTests
{
    private const string Dado = FotoERgReunidosDeTeste.Membro;

    private readonly PublicacaoDoRascunhoDeTeste _rascunho = new(DadoDoCandidato(), DadoCalculadoNoCatalogo());

    [Theory(DisplayName = "A publicação do rascunho recusa só a fase, e o painel deixa pendente o item que usa o dado dela")]
    [InlineData(UsoDoDado.DocumentoComprova, "exigencia_dado_comprovado_fora_do_processo")]
    [InlineData(UsoDoDado.CalculoCita, "derivacao_dados_citados_inexistentes")]
    [InlineData(UsoDoDado.CondicaoCita, AvaliacaoDaConformidade.CodigoDoItemDosGatilhos)]
    public async Task FaseRecusada_PublicacaoRecusaSoAFaseEPainelDeixaOItemPendente(UsoDoDado uso, string item)
    {
        JsonObject documento = Enviado(Cenario(uso, Dado), uso, Dado, faseRecusada: true);
        RascunhoDeProcessoSeletivo rascunho = _rascunho.Existe(documento);

        ConformidadeProcessoSeletivoDto painel = (await _rascunho.Cenario.PainelAsync(rascunho.Id)).Value!.Corpo;
        (Result resposta, _) = await _rascunho.PublicarAsync(rascunho);

        painel.Itens.Should().ContainSingle(conferido => conferido.Codigo == item).Which.Ok.Should().BeFalse();
        resposta.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ($"/cronograma/fases/{documento["cronograma"]!["fases"]!.AsArray().Count - 1}/tipoFaseCodigo", FaseCronogramaErrorCodes.TipoFaseNaoEncontrado));
    }

    [Theory(DisplayName = "Com a fase correta, o painel do rascunho dá por cumprido o item que usa o dado dela")]
    [InlineData(UsoDoDado.DocumentoComprova, "exigencia_dado_comprovado_fora_do_processo")]
    [InlineData(UsoDoDado.CalculoCita, "derivacao_dados_citados_inexistentes")]
    [InlineData(UsoDoDado.CondicaoCita, AvaliacaoDaConformidade.CodigoDoItemDosGatilhos)]
    public async Task FaseCorreta_PainelCumpreOItem(UsoDoDado uso, string item)
    {
        RascunhoDeProcessoSeletivo rascunho = _rascunho.Existe(Enviado(Cenario(uso, Dado), uso, Dado, faseRecusada: false));

        ConformidadeProcessoSeletivoDto painel = (await _rascunho.Cenario.PainelAsync(rascunho.Id)).Value!.Corpo;

        painel.Itens.Should().ContainSingle(conferido => conferido.Codigo == item).Which.Ok.Should().BeTrue();
    }
}
