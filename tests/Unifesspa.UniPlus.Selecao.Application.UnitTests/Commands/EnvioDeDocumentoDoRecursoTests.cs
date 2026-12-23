namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class EnvioDeDocumentoDoRecursoTests
{
    private static readonly CodigoDoFormulario Recurso = CodigoDoFormulario.Criar("RECURSO_DA_INSCRICAO").Value!;

    [Fact(DisplayName = "A inscrição não aceita arquivo de exigência do formulário de recurso, mesmo na fase da inscrição")]
    public async Task ExigenciaDoRecurso_InicioRecusaEnvio()
    {
        CenarioDosDocumentosDaInscricaoDeTeste cenario = new();
        cenario.Rascunho();
        DocumentoExigido doRecurso = DocumentoExigidoDeTeste.Novo()
            .NaFase(cenario.Laudo.ExigidoNaFaseId)
            .NoFormulario(Recurso)
            .Criar().Value!;
        DivulgacaoDeTeste.ConfigurarVersao(cenario.Processos, cenario.Codecs, cenario.Versao, ComORecurso(cenario.Configuracao, doRecurso));

        (await cenario.Iniciar(doRecurso)).Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.ExigenciaNaoEncontrada);
    }

    private static ConfiguracaoPublicada ComORecurso(ConfiguracaoPublicada original, DocumentoExigido doRecurso)
    {
        RecursoNaEtapaDeTeste.Declarar(original.Avaliacao.Etapas[0], Recurso.Valor);
        ExigenciasDeclaradas exigencias = new(
            [.. original.Exigencias.DocumentosExigidos, doRecurso],
            [.. original.Exigencias.RegrasDeComprovacao, RegraDeComprovacao.CriarRegraDeDocumento(doRecurso, 3).Value!]);

        return new ConfiguracaoPublicada(
            original.Cronograma, original.Avaliacao, original.Vagas, exigencias, ComOFormulario(original, doRecurso.ExigidoNaFaseId),
            original.DivulgacaoETaxa, original.IdentificadorLegivel);
    }

    private static ColetaDeclarada ComOFormulario(ConfiguracaoPublicada original, Guid faseId)
    {
        ColetaDeclarada coleta = original.Coleta;
        FormularioProcesso recurso = FormularioProcesso.Criar(
            new FormularioDeclarado(Recurso, faseId, Obrigatorio: false),
            CronogramaDoProcesso.Do(original.Cronograma.CronogramaFases), null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.IsencaoTaxa)).Value!;

        return new ColetaDeclarada(coleta.Campos, coleta.GruposColetados, [.. coleta.Formularios, recurso], coleta.TermosExigidos,
            coleta.OpcoesDeclaradas, coleta.RegrasDerivacao, coleta.ReferenciaTemporalDados);
    }
}
