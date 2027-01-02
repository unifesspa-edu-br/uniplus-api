namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Rascunhos;

using System.Text.Json.Nodes;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Commands.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.Services.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.DublesDoCongelamentoDeTeste;

/// <summary>
/// O rascunho de processo novo cujo documento parte de uma versão publicada conforme, com os cadastros que esse documento cita, a
/// publicação dele e o painel de conformidade.
/// </summary>
internal sealed class PublicacaoDoRascunhoDeTeste(params DadoCandidatoView[] dadosAcrescentados)
{
    public CenarioDoPainelDoRascunho Cenario { get; } = new();

    public Task<(Result Resposta, IEnumerable<object> Eventos)> PublicarAsync(RascunhoDeProcessoSeletivo rascunho)
    {
        CenarioDoRascunho cadastros = Cenario.Rascunho;
        ServicosDoCongelamentoDeTeste servicos = Cenario.Servicos.ComRepositorio(cadastros.Processos)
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
    public RascunhoDeProcessoSeletivo Existe(JsonObject documento)
    {
        CadastrarOQueODocumentoCita();
        documento.Remove("atendimento");
        documento["motivosDeDecisao"] = JsonNode.Parse(
            """[{"faseChave":"fase","tipoDeDecisaoCodigo":"HOMOLOGACAO_DAS_INSCRICOES","codigo":"HOMOLOGACAO_DEFERIDA"}]""");

        return Cenario.Rascunho.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps, documento.ToJsonString());
    }

    private void CadastrarOQueODocumentoCita()
    {
        CenarioDoRascunho cadastros = Cenario.Rascunho;
        CadastrosDasVagasDoRascunhoDeTeste.Cadastrar(cadastros);
        cadastros.GeoConhece("1504208", "Marabá");
        cadastros.BasesLegaisDoFada.ObterPorCodigoAsync(DadoDeFaseRecusadaDeTeste.BaseLegalDoAcrescimo.Codigo, Arg.Any<CancellationToken>())
            .Returns(DadoDeFaseRecusadaDeTeste.BaseLegalDoAcrescimo);
        cadastros.Regras.ListarPorReferenciasAsync(default!, default).ReturnsForAnyArgs(RegrasDoCatalogoDeTeste.Todas);
        IReadOnlyList<DadoCandidatoView> dados = CatalogoDoConjuntoBasico.Com(
            [.. dadosAcrescentados, .. CadastrosVivos.DadosDeModalidade()]);
        cadastros.DadosDoCandidato.ListarAsync(Arg.Any<CancellationToken>()).Returns(dados);
        Cenario.Servicos.ComCatalogoDeDados(cadastros.DadosDoCandidato).ComRegrasDeConsolidacao(RegrasDeConsolidacaoDeTeste.Catalogo())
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
