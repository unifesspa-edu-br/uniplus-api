namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Rascunhos;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Services;

/// <summary>
/// No processo novo, o documento recusado de uma regra que reúne vários não faz a publicação do rascunho nem o painel de
/// conformidade acusarem os outros documentos dela, que continuam se repetindo pelo grupo do formulário.
/// </summary>
public sealed class RascunhoComRegraDeComprovacaoCortadaTests
{
    private readonly PublicacaoDoRascunhoDeTeste _rascunho = new(FotoERgReunidosDeTeste.DadoDeMembro());

    [Fact(DisplayName = "A publicação do rascunho devolve só a recusa do documento com fase inexistente")]
    public async Task Publicar_DocumentoDaRegraComFaseInexistente_DevolveSoARecusaVerdadeira()
    {
        RascunhoDeProcessoSeletivo rascunho = ExisteORascunho();

        (Result resposta, _) = await _rascunho.PublicarAsync(rascunho);

        resposta.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            (FotoERgReunidosDeTeste.FaseDaFoto, DocumentoDaConfiguracaoErrorCodes.ChaveInexistente));
    }

    [Fact(DisplayName = "O painel do rascunho não marca como pendente o item das condições que citam dados conhecidos")]
    public async Task Painel_DocumentoDaRegraComFaseInexistente_NaoPendeOItemDosGatilhos()
    {
        RascunhoDeProcessoSeletivo rascunho = ExisteORascunho();

        ConformidadeProcessoSeletivoDto painel = (await _rascunho.Cenario.PainelAsync(rascunho.Id)).Value!.Corpo;

        painel.Itens.Should().Contain(static item => !item.Ok
            && item.Codigo == $"{DocumentoDaConfiguracaoErrorCodes.ChaveInexistente}:{FotoERgReunidosDeTeste.FaseDaFoto}");
        painel.Itens.Should().ContainSingle(static item => item.Codigo == AvaliacaoDaConformidade.CodigoDoItemDosGatilhos)
            .Which.Ok.Should().BeTrue();
    }

    [Fact(DisplayName = "A publicação do rascunho devolve a recusa do grupo enviado com erro, sem acusar o grupo de inexistente")]
    public async Task Publicar_GrupoComErroProprio_DevolveSoARecusaDoGrupo()
    {
        JsonObject publicado = CenarioDasExigenciasNaRetificacao.Criar(chaves: [CenarioDasExigenciasNaRetificacao.ChaveDaPublicada]).Documento;
        JsonObject documento = FotoERgReunidosDeTeste.Montar(publicado, repete: true, rgComCondicao: false,
            defeito: FotoERgReunidosDeTeste.DefeitoDoFormulario.MinimoAcimaDoMaximo,
            situacaoDaFoto: FotoERgReunidosDeTeste.SituacaoDaFoto.ValidaNoFormularioDaFamilia);

        RascunhoDeProcessoSeletivo rascunho = ExisteORascunho(documento);

        (Result resposta, _) = await _rascunho.PublicarAsync(rascunho);

        resposta.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ($"/formularios/{documento["formularios"]!.AsArray().Count - 1}/grupos/0/maximo", GrupoFormularioErrorCodes.ContagemIncoerente));
    }

    [Fact(DisplayName = "A publicação do rascunho devolve a recusa do grupo inexistente junto com a do documento")]
    public async Task Publicar_GrupoInexistente_DevolveARecusaDoGrupoJuntoComADoDocumento()
    {
        JsonObject publicado = CenarioDasExigenciasNaRetificacao.Criar(chaves: [CenarioDasExigenciasNaRetificacao.ChaveDaPublicada]).Documento;
        JsonObject documento = FotoERgReunidosDeTeste.Montar(publicado, repete: true, grupo: "GRUPO_QUE_NAO_EXISTE", rgComCondicao: false);

        RascunhoDeProcessoSeletivo rascunho = ExisteORascunho(documento);

        (Result resposta, _) = await _rascunho.PublicarAsync(rascunho);

        resposta.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            (FotoERgReunidosDeTeste.FaseDaFoto, DocumentoDaConfiguracaoErrorCodes.ChaveInexistente),
            ("/documentosExigidos/regrasDeComprovacao/0/grupoDoFormularioParaRepeticao", ValidadorRepeticaoPorGrupo.GrupoInexistente));
    }

    private RascunhoDeProcessoSeletivo ExisteORascunho(JsonObject? documento = null) =>
        _rascunho.Existe(documento ?? FotoERgReunidosDeTeste.Montar(
            CenarioDasExigenciasNaRetificacao.Criar(chaves: [CenarioDasExigenciasNaRetificacao.ChaveDaPublicada]).Documento, repete: true));
}
