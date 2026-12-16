namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

public sealed class AplicacaoDosPeriodosDaRetificacaoTests
{
    [Fact]
    public async Task AplicarAsync_SemMudancaNasExigencias_PreservaRegraESemLeituraDasIdentidades()
    {
        (ProcessoSeletivo processo, VersaoConfiguracao versaoBase) = ProcessoComRegra();
        Guid idDaRegra = processo.Declaracao().Exigencias.RegrasDeComprovacao.Single().Id;
        CenarioDoRascunho cadastros = new CenarioDoRascunho();
        ComparacaoComAVersaoBase comparacao = new(ProjecaoVaziaDeTeste.Criar(), ServicosDoCongelamentoDeTeste.EsquemaVazio());
        AplicacaoDoDocumentoDaRetificacao servico = new(new LeituraDasExigenciasDaRetificacao(cadastros.CadastrosCitados), new LeituraDasInclusoesDaRetificacao(cadastros.CadastrosCitados), new ReinclusoesDaRetificacao(new ExigenciasEFormulariosJaPublicados(Substitute.For<IProcessoSeletivoRepository>(), Substitute.For<IRegistroCodecsEnvelope>()), comparacao), comparacao);
        DocumentoDaRetificacao documento = new DocumentoDaRetificacao(AlteracoesDoDocumento.Nenhuma, new([], []), DeclaracoesDoDocumentoLidas.De(new JsonObject()), new JsonObject());
        InstanteDoComando instante = new InstanteDoComando(DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow));

        Result<DocumentoAplicado> resultado = await servico.AplicarAsync(documento, versaoBase, processo, instante, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        processo.Declaracao().Exigencias.RegrasDeComprovacao.Single().Id.Should().Be(idDaRegra);
        await cadastros.TiposDeDocumento.DidNotReceiveWithAnyArgs().ListarVivosPorCodigosAsync(default!, default);
    }

    private static (ProcessoSeletivo Processo, VersaoConfiguracao Versao) ProcessoComRegra()
    {
        ProcessoSeletivo processo = PublicacaoDeTeste.NovoProcessoConforme();
        RequisitosDoDocumento requisitos = new(FormatosPermitidos.Criar(false, [("PDF", null)]).Value!, null,
            new PrazoDeEmissaoBuilder().SemPrazo().Construir(), new ValidadeDoDocumentoBuilder().NaoExige().Construir());
        DocumentoExigido exigencia = new DocumentoExigidoBuilder().NaFase(processo.CronogramaFases.Single().Id).ComRequisitos(requisitos).ComIndeferimento(new(false, null, [])).Construir();
        processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(exigencia, 0).Value!]).IsSuccess.Should().BeTrue();
        VersaoConfiguracao versao = PublicacaoDeTeste.Publicar(processo);
        return (processo, versao);
    }
}
