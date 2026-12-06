namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Rascunhos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Rascunhos.JulgamentoDoRascunhoDeTeste;

/// <summary>
/// O rascunho cujo formulário de inscrição traz um só item e não o conjunto básico inteiro: o painel e a conferência da publicação
/// recopiam o conjunto antes de julgar, cada um sobre o seu processo, e apontam sempre o que existe no documento enviado.
/// </summary>
public sealed class ParidadeDoRascunhoDeConjuntoBasicoAntigoTests
{
    private readonly JulgamentoDoRascunhoDeTeste _julgador = new();

    private const string Lista = "/formularios/0/itens";

    private static string DocumentoDeUmItem() => DocumentoCom(
        Identificacao().Replace("IMPORTACAO_EXTERNA", "INSCRICAO_PROPRIA", StringComparison.Ordinal),
        """ "cronograma": { "fases": [{ "chave": "inscricao", "tipoFaseCodigo": "INSCRICAO" }] }, "formularios": [{ "codigo": "INSCRICAO", "obrigatorio": true, "faseChave": "inscricao", "titulo": "Inscrição", "inicioDoEnvio": "2027-03-01T00:00:00Z", "fimDoEnvio": "2027-03-10T00:00:00Z", "paginas": [{ "codigo": "DADOS", "ordem": 0, "tipo": "SECAO", "titulo": "Dados" }, { "codigo": "REVISAO", "ordem": 1, "tipo": "BLOCO", "bloco": "REVISAO_E_ACEITE", "titulo": "Revisão" }], "itens": [{ "codigoDoDado": "NOME_PAI", "paginaCodigo": "DADOS", "ordem": 0, "rotulo": "Pai", "obrigatoriedade": { "tipo": "SEMPRE" } }] }], """);

    private void ConfigurarOCatalogo(bool naInscricao, string? semODado = null)
    {
        _julgador.Cenario.DadosDoCandidato.ListarAsync(Arg.Any<CancellationToken>()).Returns(
            [.. CatalogoDoConjuntoBasico.Com([])
                .Where(dado => dado.Codigo != semODado)
                .Select(dado => dado with { PontoResolucao = naInscricao || dado.Codigo == "IDADE_NA_DATA_DO_ENVIO"
                    ? PontoDeResolucaoDaInscricao.Codigo : "RESULTADO_FINAL" })]);
        _julgador.CatalogoConfigurado = true;
    }

    private static string[] CodigosComPonteiro(IEnumerable<ItemConformidadeDto> itens) =>
        [.. itens.Where(static item => !item.Ok && item.Codigo.Contains(":/formularios", StringComparison.Ordinal)).Select(static item => item.Codigo)];

    private static string[] CodigosComPonteiro(IEnumerable<FieldError> causas) =>
        [.. causas.Where(static causa => causa.Field?.StartsWith("/formularios", StringComparison.Ordinal) == true).Select(static causa => $"{causa.Error.Code}:{causa.Field}")];

    [Fact(DisplayName = "Com o catálogo situado na inscrição, o rascunho de conjunto antigo não tem causa nem item pendente sobre os formulários")]
    public async Task ConjuntoAntigoComCatalogoNaInscricao_SemCausaSobreOsFormularios()
    {
        ConfigurarOCatalogo(naInscricao: true);

        ResultadoDoJulgamento julgamento = await _julgador.JulgarODocumentoAsync(DocumentoDeUmItem());

        julgamento.Conferencia.Errors.Select(static causa => causa.Error.Code).Should().NotContain("ProcessoSeletivo.CitaDadoNaoConhecido");
        julgamento.Painel.Itens.Should().NotContain(static item => item.Codigo.Contains("conjunto_basico", StringComparison.Ordinal));
        CodigosComPonteiro(julgamento.Painel.Itens).Should().BeEmpty();
        CodigosComPonteiro(julgamento.Conferencia.Errors).Should().BeEmpty();
    }

    [Fact(DisplayName = "A recusa sobre o item que o congelamento acrescentou aponta a lista de itens na conferência, e o painel a mostra pendente, sem lançar")]
    public async Task ItemAcrescentadoRecusadoComCatalogoAtual_ApontaAListaNosDois()
    {
        ConfigurarOCatalogo(naInscricao: false);

        ResultadoDoJulgamento julgamento = await _julgador.JulgarODocumentoAsync(DocumentoDeUmItem());

        julgamento.ProcessoDoPainel.DomainEvents.Should().BeEmpty("o painel recopia em memória e não gera evento");
        Pendentes(julgamento.Painel).Should().Contain("formulario_regra_cita_dado_conhecido");
        julgamento.Conferencia.Errors.Where(static causa => causa.Error.Code == "GrafoFormulario.CitaDadoNaoConhecido")
            .Should().NotBeEmpty().And.OnlyContain(static causa => causa.Field == Lista).And.Contain(static causa => causa.Origem == "DESEJA_NOME_SOCIAL");
    }

    [Fact(DisplayName = "A recusa da recópia aparece no painel, na mesma ordem, como as causas da conferência")]
    public async Task RecopiaRecusada_PainelTrazAsMesmasCausasDaConferencia()
    {
        ConfigurarOCatalogo(naInscricao: false, semODado: "DESEJA_NOME_SOCIAL");

        ResultadoDoJulgamento julgamento = await _julgador.JulgarODocumentoAsync(DocumentoDeUmItem());

        string[] daConferencia = CodigosComPonteiro(julgamento.Conferencia.Errors);
        daConferencia.Should().NotBeEmpty();
        CodigosComPonteiro(julgamento.Painel.Itens).Should().Equal(daConferencia);
    }

    private static string FormularioDeInscricao(string codigo, bool obrigatorio, string fim) =>
        $$""" { "codigo": "{{codigo}}", "obrigatorio": {{(obrigatorio ? "true" : "false")}}, "faseChave": "inscricao", "titulo": "Formulário", "inicioDoEnvio": "2027-03-01T00:00:00Z", "fimDoEnvio": "{{fim}}", "paginas": [{ "codigo": "DADOS", "ordem": 0, "tipo": "SECAO", "titulo": "Dados" }, { "codigo": "REVISAO", "ordem": 1, "tipo": "BLOCO", "bloco": "REVISAO_E_ACEITE", "titulo": "Revisão" }], "itens": [{ "codigoDoDado": "NOME_PAI", "paginaCodigo": "DADOS", "ordem": 0, "rotulo": "Pai", "obrigatoriedade": { "tipo": "SEMPRE" } }] } """;

    [Fact(DisplayName = "Com os formulários fora da ordem e o dado repetido em outro formulário, a leitura recusa o repetido e o erro de prazo sai no mesmo lote")]
    public async Task FormulariosForaDeOrdem_DadoRepetido_LeituraEPrazoNoMesmoLote()
    {
        ConfigurarOCatalogo(naInscricao: true);
        string fase = """ { "chave": "inscricao", "tipoFaseCodigo": "INSCRICAO", "inicio": "2027-03-01T00:00:00Z", "fim": "2027-03-05T00:00:00Z" } """;
        string outro = FormularioDeInscricao("ZZZ_FICTICIO", false, "2027-03-04T00:00:00Z");
        string inscricao = FormularioDeInscricao("INSCRICAO", true, "2027-03-10T00:00:00Z");
        string documento = DocumentoCom(
            Identificacao().Replace("IMPORTACAO_EXTERNA", "INSCRICAO_PROPRIA", StringComparison.Ordinal),
            $$""" "cronograma": { "fases": [{{fase}}] }, "formularios": [{{outro}}, {{inscricao}}], """);

        ResultadoDoJulgamento julgamento = await _julgador.JulgarODocumentoAsync(documento);

        string[] campos = [.. julgamento.Conferencia.Errors.Select(static causa => $"{causa.Error.Code}@{causa.Field}")];
        campos.Should().Contain("DadoColetado.DadoDuplicado@/formularios/1/itens/0/codigoDoDado");
        campos.Should().Contain("FormularioProcesso.PrazoDeEnvioTerminaDepoisDaFase@/formularios/1/fimDoEnvio");
        campos.Should().NotContain(static campo => campo.EndsWith("@/formularios/1/itens", StringComparison.Ordinal));
    }
}
