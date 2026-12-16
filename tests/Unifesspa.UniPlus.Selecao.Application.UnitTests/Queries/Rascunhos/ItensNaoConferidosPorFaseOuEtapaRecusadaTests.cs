namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Rascunhos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Rascunhos.JulgamentoDoRascunhoDeTeste;

public sealed class ItensNaoConferidosPorFaseOuEtapaRecusadaTests
{
    private const string FaseRecusada = """{ "chave": "recusada", "tipoFaseCodigo": "INEXISTENTE" }""";
    private const string EtapaRecusada = "\"etapas\": [{ \"chave\": \"prova\", \"faseChave\": \"inscricao\", \"tipoEtapaCodigo\": \"INEXISTENTE\", \"condicaoDoPublico\": [[{\"codigoDoDado\": \"MODALIDADE\", \"operador\": \"IGUAL\", \"valor\": \"AC\"}]] }],";
    private readonly JulgamentoDoRascunhoDeTeste _julgador = new();

    [Fact]
    public async Task ExigenciaCitaFaseRecusada_ItensPendentesEConferenciaSemRecusaDoDocumento()
    {
        string exigencia = ExigenciaComBaseLegal.Replace("\"faseChave\": \"inscricao\"", "\"faseChave\": \"recusada\"", StringComparison.Ordinal);
        ResultadoDoJulgamento julgamento = await JulgarAsync(exigencia, faseRecusada: true);

        VerificarLeituraEConferencia(julgamento, await JulgarAsync(string.Empty, faseRecusada: true), "/cronograma/fases/1/tipoFaseCodigo");
    }

    [Fact]
    public async Task ExigenciaCitaEtapaRecusada_ItensPendentesEConferenciaSemRecusaDoDocumento()
    {
        string exigencia = ExigenciaComBaseLegal.Replace("\"faseChave\": \"inscricao\"", "\"faseChave\": \"inscricao\", \"etapaChave\": \"prova\"", StringComparison.Ordinal);
        ResultadoDoJulgamento julgamento = await JulgarAsync(exigencia, etapaRecusada: true);

        VerificarLeituraEConferencia(julgamento, await JulgarAsync(string.Empty, etapaRecusada: true), "/etapas/0/tipoEtapaCodigo");
    }

    [Theory]
    [InlineData("prazoDeEmissao", "\"escolha\": \"COM_PRAZO\", \"valor\": 90, \"unidade\": \"DIAS\", \"efeitoForaDoPrazo\": \"RECUSAR_DOCUMENTO\"")]
    [InlineData("validade", "\"escolha\": \"EXIGE_DOCUMENTO_VALIDO\", \"efeitoDoVencimento\": \"RECUSAR_DOCUMENTO\"")]
    public async Task ReferenciaTemporalCitaFaseRecusada_ItensPendentesSemRecusaDoDocumento(string campo, string detalhes)
    {
        string referencia = "\"referencia\": { \"tipo\": \"INICIO_DA_FASE\", \"faseChave\": \"recusada\" }";
        string exigencia = ExigenciaComBaseLegal.Replace("\"obrigatorio\": true", $"\"{campo}\": {{ {detalhes}, {referencia} }}, \"obrigatorio\": true", StringComparison.Ordinal);
        ResultadoDoJulgamento julgamento = await JulgarAsync(exigencia, faseRecusada: true);

        VerificarLeituraEConferencia(julgamento, await JulgarAsync(string.Empty, faseRecusada: true), "/cronograma/fases/1/tipoFaseCodigo");
    }

    private static (string? Campo, string? Codigo, string? Origem) Recusa(FieldError recusa) =>
        (recusa.Field, recusa.Error.Code, recusa.Origem);

    private async Task<ResultadoDoJulgamento> JulgarAsync(string exigencia, bool faseRecusada = false, bool etapaRecusada = false)
    {
        _julgador.ConfigurarTipoDeDocumento();
        _julgador.Cenario.DadosDoCandidato.ListarAsync(Arg.Any<CancellationToken>())
            .Returns(CatalogoDoConjuntoBasico.Com(CadastrosVivos.DadosDeModalidade()));
        string blocos = Blocos(true, exigencia.Length == 0 ? string.Empty : RegraDoComprovante).Replace(Exigencia, exigencia, StringComparison.Ordinal);
        if (faseRecusada)
        {
            blocos = blocos.Replace("\"tipoFaseCodigo\": \"INSCRICAO\" }]", $"\"tipoFaseCodigo\": \"INSCRICAO\" }}, {FaseRecusada}]", StringComparison.Ordinal);
        }
        return await _julgador.JulgarODocumentoAsync(DocumentoCom(Identificacao(), (etapaRecusada ? EtapaRecusada : string.Empty) + blocos));
    }

    private static void VerificarLeituraEConferencia(ResultadoDoJulgamento julgamento, ResultadoDoJulgamento semOExigido, string campo)
    {
        string[] codigos = [CodigoDaCobertura, "exigencias_base_legal_nao_resolvida", "exigencia_repete_por_grupo_do_formulario"];
        foreach (string codigo in codigos)
        {
            ItemConformidadeDto item = julgamento.Painel.Itens.Should().ContainSingle(i => i.Codigo == codigo).Subject;
            item.Ok.Should().BeFalse();
            item.Mensagem.Should().EndWith(SufixoNaoConferido);
        }
        julgamento.Origem.PosicoesNoDocumento.PartesRecusadas.Should().ContainSingle().Which.Causa.Field.Should().Be(campo);
        julgamento.Conferencia.IsSuccess.Should().BeFalse();
        julgamento.Conferencia.Errors.Select(Recusa).Should().Equal(semOExigido.Conferencia.Errors.Select(Recusa));
    }
}
