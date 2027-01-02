namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ColetaLidaDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

/// <summary>
/// Toda recusa de parte interna aparece, a causa de uma parte não esconde a das outras, a condição ausente vale sempre e a vazia nunca
/// vale, e as partes recusadas saem na ordem do documento: formulários, referência temporal, cálculos, taxa e divulgação.
/// </summary>
public sealed class LeituraDaColetaAcumulandoCausasTests
{
    private static readonly JsonElement Um = JsonSerializer.SerializeToElement(1);

    private static string?[] Ponteiros(ColetaLida lida) => [.. Causas(lida).Select(static causa => causa.Ponteiro)];

    private static DeclaracoesDoDocumento Documento(IReadOnlyList<FaseNoDocumento> fases) => new(DocumentoLidoDeTeste.Identificacao(), fases);

    [Fact(DisplayName = "A condição de exibição inválida de uma página aparece, e o formulário que a tem é recusado por inteiro")]
    public void PaginaComCondicaoInvalida_RecusaOFormularioComACausa()
    {
        FormularioNoDocumento formulario = DoFormulario(0);
        PaginaNoDocumento pagina = formulario.Paginas[0] with { Exibicao = [[new(Renda, "OPERADOR_QUE_NAO_EXISTE", Um)]] };

        ColetaLida lida = Ler(formulario with { Paginas = [pagina, formulario.Paginas[1]] });

        lida.Coleta.Formularios.Should().BeEmpty();
        Ponteiros(lida).Should().ContainSingle().Which.Should().StartWith("/formularios/0/paginas/0/exibicao/0/0");
        lida.Origem.FormularioPodeTerFicadoDeFora(Formulario).Should().BeTrue();
    }

    [Fact(DisplayName = "O dado inexistente e as opções de código repetido do mesmo item voltam juntos")]
    public void DadoInexistenteEOpcoesRepetidas_VoltamJuntos()
    {
        ItemNoDocumento item = Item(0, "DADO_QUE_NAO_EXISTE", 1).ComOpcoes(new(0, "A", "Primeira"), new(1, "A", "Repetida"), new(2, "A", "Outra repetida"));

        ColetaLida lida = Ler(DoFormulario(0).ComItens(item));

        Ponteiros(lida).Should().Equal(
            "/formularios/0/itens/0/codigoDoDado", "/formularios/0/itens/0/opcoes/1/codigo", "/formularios/0/itens/0/opcoes/2/codigo");
        lida.Coleta.OpcoesDeclaradas.Should().BeEmpty();
    }

    [Fact(DisplayName = "O código do formulário recusado não esconde a obrigatoriedade que falta")]
    public void CodigoERecusa_AcumulamComAObrigatoriedade()
    {
        ColetaLida lida = Ler(DoFormulario(0, "com defeito") with { Obrigatorio = null });

        Ponteiros(lida).Should().Equal("/formularios/0/codigo", "/formularios/0/obrigatorio");
    }

    [Fact(DisplayName = "A data específica sem data e a fase inexistente voltam juntas na referência temporal")]
    public void ReferenciaComFaseInexistente_ConfereTipoEData()
    {
        ColetaLida lida = Ler(Documento(Fases()) with { ReferenciaTemporal = new("DATA_ESPECIFICA", null, "fase-digitada") }, CadastrosDaColeta());

        Ponteiros(lida).Should().Equal("/coleta/referenciaTemporalDosDados/faseChave", "/coleta/referenciaTemporalDosDados/data");
    }

    [Fact(DisplayName = "A fase que a leitura recusou corta a referência sem causa nova, mas o tipo e a data sem coerência continuam recusados")]
    public void ReferenciaComFaseRecusada_ConfereTipoEData()
    {
        FaseNoDocumento[] fases = [.. Fases(), Fase(2, "quebrada", "TIPO_DE_FASE_QUE_NAO_EXISTE")];
        ColetaLida cortada = Ler(Documento(fases) with { ReferenciaTemporal = new("INICIO_FASE", null, "quebrada") }, CadastrosDaColeta());
        ColetaLida recusada = Ler(Documento(fases) with { ReferenciaTemporal = new("DATA_ESPECIFICA", null, "quebrada") }, CadastrosDaColeta());

        cortada.Coleta.ReferenciaTemporalDados.Should().BeNull();
        Ponteiros(cortada).Should().BeEmpty();
        Ponteiros(recusada).Should().Equal("/coleta/referenciaTemporalDosDados/data");
    }

    [Fact(DisplayName = "As partes recusadas saem na ordem do documento: formulários, referência temporal e cálculos")]
    public void PartesRecusadas_SaemNaOrdemDoDocumento()
    {
        DeclaracoesDoDocumento documento = Documento(Fases()) with
        {
            Formularios = [DoFormulario(0, "com defeito")],
            ReferenciaTemporal = new("DATA_ESPECIFICA", null, null),
            CalculosDosDados = [Calculo(0, "DADO_QUE_NAO_EXISTE")],
        };

        Ponteiros(Ler(documento, CadastrosDaColeta())).Select(static ponteiro => string.Join('/', ponteiro!.Split('/').Take(3))).Distinct().Should().Equal(
            "/formularios/0", "/coleta/referenciaTemporalDosDados", "/coleta/calculosDosDados");
    }

    [Fact(DisplayName = "A condição ausente vale sempre e a lista vazia é recusada no campo da condição, porque a declaração não guarda condição que nunca vale")]
    public void CondicaoAusenteEVazia_TemTratamentosDistintos()
    {
        ItemNoDocumento sempre = Item(0, Renda, 1);
        ItemNoDocumento vazia = Item(1, Escolaridade, 2) with { Exibicao = [] };

        ColetaLida lida = Ler(DoFormulario(0).ComItens(sempre, vazia));

        lida.Coleta.Campos.Should().ContainSingle().Which.Exibicao.Should().BeNull();
        Causas(lida).Should().Equal(("/formularios/0/itens/1/exibicao", "ClausulaDnf.ClausulaVazia"));
    }

    [Fact(DisplayName = "A obrigatoriedade condicional de lista vazia e o impedimento de lista vazia são recusados, e o impedimento sem condição também")]
    public void ObrigatoriedadeEImpedimento_ComListaVazia_SaoRecusados()
    {
        ItemNoDocumento obrigatoriedadeVazia = Item(0, Renda, 1) with { Obrigatoriedade = new("QUANDO", []) };
        ItemNoDocumento impedimentoVazio = Item(1, Escolaridade, 2) with { Impedimento = new([], "Mensagem do impedimento.") };

        ColetaLida lida = Ler(DoFormulario(0).ComItens(obrigatoriedadeVazia, impedimentoVazio));

        lida.Coleta.Campos.Should().BeEmpty();
        Ponteiros(lida).Should().Equal("/formularios/0/itens/0/obrigatoriedade/quando", "/formularios/0/itens/1/impedimento/quando");
    }

    [Fact(DisplayName = "A regra de cálculo sem condição vale sempre, e a de lista vazia é recusada no campo da condição")]
    public void RegraDeCalculo_SemCondicaoEListaVazia()
    {
        RegraDoCalculoNoDocumento semCondicao = new(0, null, null);
        RegraDoCalculoNoDocumento vazia = new(0, null, []);

        ColetaLida valida = LerCalculos(Calculo(0, BaixaRenda, semCondicao));
        ColetaLida recusada = LerCalculos(Calculo(0, BaixaRenda, vazia));

        valida.Coleta.RegrasDerivacao.Single().Regras.Single().Condicoes.Should().BeEmpty();
        Ponteiros(recusada).Should().Equal("/coleta/calculosDosDados/0/regras/0/quando");
        recusada.Coleta.RegrasDerivacao.Should().BeEmpty();
    }
}
