namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Rascunhos;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Commands.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.DublesDoCongelamentoDeTeste;

/// <summary>
/// No processo novo, o documento recusado de uma regra que reúne vários não faz a publicação do rascunho nem o painel de
/// conformidade acusarem os outros documentos dela, que continuam se repetindo pelo grupo do formulário.
/// </summary>
public sealed class RascunhoComRegraDeComprovacaoCortadaTests
{
    private readonly CenarioDoPainelDoRascunho _cenario = new();

    [Fact(DisplayName = "A publicação do rascunho devolve só a recusa do documento com fase inexistente")]
    public async Task Publicar_DocumentoDaRegraComFaseInexistente_DevolveSoARecusaVerdadeira()
    {
        RascunhoDeProcessoSeletivo rascunho = ExisteORascunho();

        (Result resposta, _) = await PublicarAsync(rascunho);

        resposta.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            (FotoERgReunidosDeTeste.FaseDaFoto, DocumentoDaConfiguracaoErrorCodes.ChaveInexistente));
    }

    [Fact(DisplayName = "O painel do rascunho não marca como pendente o item das condições que citam dados conhecidos")]
    public async Task Painel_DocumentoDaRegraComFaseInexistente_NaoPendeOItemDosGatilhos()
    {
        RascunhoDeProcessoSeletivo rascunho = ExisteORascunho();

        ConformidadeProcessoSeletivoDto painel = (await _cenario.PainelAsync(rascunho.Id)).Value!.Corpo;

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

        (Result resposta, _) = await PublicarAsync(rascunho);

        resposta.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ($"/formularios/{documento["formularios"]!.AsArray().Count - 1}/grupos/0/maximo", GrupoFormularioErrorCodes.ContagemIncoerente));
    }

    [Fact(DisplayName = "A publicação do rascunho devolve a recusa do grupo inexistente junto com a do documento")]
    public async Task Publicar_GrupoInexistente_DevolveARecusaDoGrupoJuntoComADoDocumento()
    {
        JsonObject publicado = CenarioDasExigenciasNaRetificacao.Criar(chaves: [CenarioDasExigenciasNaRetificacao.ChaveDaPublicada]).Documento;
        JsonObject documento = FotoERgReunidosDeTeste.Montar(publicado, repete: true, grupo: "GRUPO_QUE_NAO_EXISTE", rgComCondicao: false);

        RascunhoDeProcessoSeletivo rascunho = ExisteORascunho(documento);

        (Result resposta, _) = await PublicarAsync(rascunho);

        resposta.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            (FotoERgReunidosDeTeste.FaseDaFoto, DocumentoDaConfiguracaoErrorCodes.ChaveInexistente),
            ("/documentosExigidos/regrasDeComprovacao/0/grupoDoFormularioParaRepeticao", ValidadorRepeticaoPorGrupo.GrupoInexistente));
    }

    private Task<(Result Resposta, IEnumerable<object> Eventos)> PublicarAsync(RascunhoDeProcessoSeletivo rascunho)
    {
        CenarioDoRascunho cadastros = _cenario.Rascunho;
        ServicosDoCongelamentoDeTeste servicos = _cenario.Servicos.ComRepositorio(cadastros.Processos)
            .ComUnitOfWork(cadastros.UnitOfWork).ComDocumentos(RepositorioDeDocumento(rascunho.Id));
        PublicarRascunhoDeProcessoSeletivoCommand comando = new(rascunho.Id, CenarioDoRascunho.Precondicao(rascunho),
            new EditalDeclarado("001/2026", null, null, Guid.CreateVersion7(), null), PublicacaoDeTeste.NovoAto());

        return PublicarRascunhoDeProcessoSeletivoCommandHandler.Handle(
            comando, cadastros.Bloqueio, servicos.LeituraDoInstante(),
            new ConfiguracaoDoRascunhoAPublicar(cadastros.Leitura, cadastros.UnidadesDoDocumento), servicos.Congelamento(),
            new RegistroDoProcessoDoRascunho(cadastros.Processos, servicos.MotivosEscolhidos, cadastros.Rascunhos), CancellationToken.None);
    }

    // O documento parte de uma versão publicada conforme; ganha o motivo que a homologação exige e perde o atendimento especializado,
    // cujos recursos o cenário não cadastra.
    private RascunhoDeProcessoSeletivo ExisteORascunho(JsonObject? documento = null)
    {
        CadastrarOQueODocumentoCita();
        documento ??= FotoERgReunidosDeTeste.Montar(
            CenarioDasExigenciasNaRetificacao.Criar(chaves: [CenarioDasExigenciasNaRetificacao.ChaveDaPublicada]).Documento, repete: true);
        documento.Remove("atendimento");
        documento["motivosDeDecisao"] = JsonNode.Parse(
            """[{"faseChave":"fase","tipoDeDecisaoCodigo":"HOMOLOGACAO_DAS_INSCRICOES","codigo":"HOMOLOGACAO_DEFERIDA"}]""");

        return _cenario.Rascunho.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps, documento.ToJsonString());
    }

    private void CadastrarOQueODocumentoCita()
    {
        CenarioDoRascunho cadastros = _cenario.Rascunho;
        CadastrosDasVagasDoRascunhoDeTeste.Cadastrar(cadastros);
        cadastros.GeoConhece("1504208", "Marabá");
        cadastros.Regras.ListarPorReferenciasAsync(default!, default).ReturnsForAnyArgs(RegrasDoCatalogoDeTeste.Todas);
        IReadOnlyList<DadoCandidatoView> dados = CatalogoDoConjuntoBasico.Com(
            [FotoERgReunidosDeTeste.DadoDeMembro(), .. CadastrosVivos.DadosDeModalidade()]);
        cadastros.DadosDoCandidato.ListarAsync(Arg.Any<CancellationToken>()).Returns(dados);
        _cenario.Servicos.ComCatalogoDeDados(cadastros.DadosDoCandidato).ComRegrasDeConsolidacao(RegrasDeConsolidacaoDeTeste.Catalogo())
            .ComUnidades(ResolvedorDeUnidadeDeTeste.Com(new UnidadeResponsavelSnapshot(
                CenarioDoRascunho.Ceps.Id, CenarioDoRascunho.Ceps.Sigla, CenarioDoRascunho.Ceps.Codigo, CenarioDoRascunho.Ceps.Nome)));
        CadastrarTiposCitados(cadastros);
    }

    private static void CadastrarTiposCitados(CenarioDoRascunho cadastros)
    {
        cadastros.Tipos.ObterAtivoPorCodigoAsync("SISU", Arg.Any<CancellationToken>())
            .Returns(new TipoProcessoView(Guid.CreateVersion7(), "SISU", "SiSU", null));
        cadastros.TiposFase.ListarVivasPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoFaseView(Guid.CreateVersion7(), "RESULTADO_FINAL", "Resultado final", null, true, false, null, true, false, false, "NO_EDITAL")]);
        cadastros.TiposDeBanca.ListarVivosPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoBancaView(Guid.CreateVersion7(), TipoDeBanca.HomologacaoDasInscricoes, "Banca de homologação das inscrições", null, null,
                PapelDaBanca.AvaliaOMerito, false, false, [TipoMotivoDeDecisao.HomologacaoDasInscricoes])]);
        cadastros.TiposDeEtapa.ListarAtivosPorCodigosAsync(default!, default).ReturnsForAnyArgs([CadastrosVivos.TipoEtapa("PROVA_OBJETIVA")]);
        cadastros.TiposDeDocumento.ListarVivosPorCodigosAsync(default!, default).ReturnsForAnyArgs([CadastrosVivos.TipoDocumento("LAUDO_MEDICO")]);
        cadastros.Motivos.ListarPorCodigosAsync(default!, default).ReturnsForAnyArgs([MotivosDaHomologacaoDeTeste.NovaOrigemFavoravel()]);
    }
}
