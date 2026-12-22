namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services.ApoioDaAvaliacaoDosDocumentos;

/// <summary>
/// A inscrição aberta num processo que pede, na habilitação, o cancelamento do vínculo ativo de graduação: o vínculo
/// ainda não é conhecido, e a exigência não impede o envio, não conta como pendente nem sai no comprovante.
/// </summary>
public sealed class VinculoComAUnifesspaNaInscricaoTests
{
    private readonly DocumentoExigido _daInscricao = Condicional(FaseDaInscricao, (BaixaRenda, true));
    private readonly DocumentoExigido _doVinculo = CancelamentoNaHabilitacao();

    [Fact(DisplayName = "Na inscrição, a exigência pelo vínculo ativo depende de fase posterior e não conta como pendente")]
    public void Avaliar_SemValorDoVinculo_DependeDeFasePosteriorSemPendencia()
    {
        ResultadoDaAvaliacaoDaInscricao avaliacao = AvaliarInscricao(comDocumentoDaInscricao: false);

        Situacao(avaliacao, _doVinculo).Should().Be(SituacaoDoDocumento.DependeDeFasePosterior);
        avaliacao.Documentos.PendenciasPorFase.Should().BeEmpty();
        avaliacao.Documentos.Ausentes.SelectMany(static a => a.Alternativas).Select(static d => d.Id).Should().Equal(_daInscricao.Id);
    }

    [Fact(DisplayName = "A inscrição é enviada sem o documento do vínculo ativo, e o comprovante não o cita")]
    public void Submeter_SemODocumentoDoVinculo_AceitaEOComprovanteNaoOCita()
    {
        Result<ComprovanteInscricao> envio = InscricaoDeTeste.SubmeterCom(InscricaoDeTeste.NovaInscricao(), AvaliarInscricao(comDocumentoDaInscricao: true));

        envio.IsSuccess.Should().BeTrue(envio.Error?.Message);
        envio.Value!.Documentos.Select(static d => d.ExigenciaId).Should().Equal(_daInscricao.Id);
    }

    [Fact(DisplayName = "O envio é recusado só pelo documento da própria inscrição que falta, nunca pelo do vínculo ativo")]
    public void Submeter_SemODocumentoDaInscricao_RecusaSoPorEle()
    {
        Result<ComprovanteInscricao> envio = InscricaoDeTeste.SubmeterCom(InscricaoDeTeste.NovaInscricao(), AvaliarInscricao(comDocumentoDaInscricao: false));

        envio.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ($"documentos.{_daInscricao.Id}", InscricaoErrorCodes.DocumentoObrigatorioAusente));
    }

    private ResultadoDaAvaliacaoDaInscricao AvaliarInscricao(bool comDocumentoDaInscricao) =>
        Avaliar(Configuracao(_daInscricao, soNaHabilitacao: _doVinculo), Respostas((BaixaRenda, true), (PediuFator, false)),
            apresentacoes: comDocumentoDaInscricao ? Enviados(_daInscricao) : null);

    private static DocumentoExigido CancelamentoNaHabilitacao() =>
        new Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.DocumentoExigidoBuilder()
            .ComTipo(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "CANCELAMENTO", "Requerimento de cancelamento", "CAT", ProtecaoDoDocumentoDeTeste.Pessoal))
            .ComMomento(new MomentoDaExigencia(FaseDaHabilitacao.Id, null, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao)))
            .ComAplicabilidade(new AplicabilidadeDaExigencia(Aplicabilidade.Condicional,
                [CondicaoGatilho.Criar(0, "VINCULO_ATIVO_GRADUACAO_UNIFESSPA", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!]))
            .ComIndeferimento(new IndeferimentoDoDocumento(true, null, []))
            .ComRequisitos(new RequisitosDoDocumento(Qualquer, null, null, null))
            .ComDados(null)
            .Criar().Value!;
}
