namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.DocumentosDoResultado;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static DocumentoDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.PessoasDeTeste;

public sealed class ContratoDoDocumentoDoResultadoTests
{
    // A lista é exata: campo de CPF, dicionário ou conteúdo livre que se acrescente a um tipo de saída faz o teste falhar.
    [Fact(DisplayName = "Os tipos de saída têm só as propriedades do documento, e nenhuma é de CPF")]
    public void TiposDeSaida_SoAsPropriedadesDoDocumento()
    {
        ConteudoDoDocumentoDoResultado documento = Preenchido();
        object[] saidas =
        [
            documento, .. documento.Classificacao.SelectMany(static c => c.Linhas).Select(static l => l.Eliminacao).OfType<object>(),
            new CausasDaEliminacaoNoCurso(["Nota abaixo de 400 em Redação"]),
        ];

        saidas.SelectMany(static saida => Propriedades(JsonSerializer.SerializeToNode(saida))).Distinct().Should().BeEquivalentTo(
            "Classificacao", "ListaDeEspera", "OfertaCursoOrigemId", "Curso", "Linhas", "Codigo", "CursoNome", "CursoGrau",
            "UnidadeOfertanteNome", "CidadeDoLocalDeOferta", "RegimeDeTurno", "Turnos", "Posicao", "NumeroInscricao", "Nome", "NotaFinal",
            "Vaga", "Pessoa", "ModalidadeDaVaga", "ModalidadeUtilizada", "Situacao", "Eliminacao", "Modalidade", "Colocacao", "Motivo",
            "ItensDescumpridos", "Causas");
    }

    [Fact(DisplayName = "O texto dos registros com dado de pessoa não mostra número, nome nem motivo")]
    public void ToString_RegistrosComDadoDePessoa_SemODado()
    {
        IdentificacaoPublica pessoa = new("00000101", "Fernanda Laura Nicole Drumond");
        object[] registros =
        [
            pessoa,
            new InscricaoNoDocumento(Guid.Empty, "00000101", "Fernanda Laura Nicole Drumond", DocumentoDeTeste.Motivo),
            new LinhaDaClassificacao(pessoa, 1, 700m, null, SituacaoNoDocumento.Eliminada, Motivo),
            new LinhaDaListaDeEspera(pessoa, "AC — Ampla concorrência", 1),
            Motivo,
            new CausasDaEliminacaoNoCurso(["Nota abaixo de 400 em Redação"]),
        ];

        registros.Select(static r => r.ToString()).Should().AllSatisfy(
            static texto => texto.Should().NotContainAny("00000101", "Fernanda", "Não atendeu", "Item 5.1", "700", "AC —", "Redação"));
    }

    [Theory(DisplayName = "Cada situação tem um texto no documento")]
    [InlineData(SituacaoNoDocumento.ClassificadaEmVaga, "Classificado")]
    [InlineData(SituacaoNoDocumento.EmListaDeEspera, "Em lista de espera (ver Anexo II)")]
    [InlineData(SituacaoNoDocumento.ClassificadaEmOutroCurso, "Classificado em outro curso")]
    [InlineData(SituacaoNoDocumento.NaoClassificada, "Não classificado")]
    [InlineData(SituacaoNoDocumento.Eliminada, "Eliminado")]
    public void De_Situacao_Texto(SituacaoNoDocumento situacao, string texto) => TextosDaSituacaoNoDocumento.De(situacao).Should().Be(texto);

    [Fact(DisplayName = "Cada anexo tem o seu título")]
    public void TextosDosAnexos_Titulos() =>
        new[] { TextosDosAnexosDoResultado.TituloDaClassificacao, TextosDosAnexosDoResultado.TituloDaListaDeEspera }
            .Should().Equal("Anexo I – Classificação", "Anexo II – Lista de espera");

    [Fact(DisplayName = "Cada papel do resultado tem um texto, e o que não existe é recusado")]
    public void DoPapel_Texto()
    {
        TextosDosAnexosDoResultado.DoPapel(PapelDaPublicacaoPrevista.Preliminar).Should().Be("preliminar");
        TextosDosAnexosDoResultado.DoPapel(PapelDaPublicacaoPrevista.Definitivo).Should().Be("definitivo");
        FluentActions.Invoking(static () => TextosDosAnexosDoResultado.DoPapel(default)).Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact(DisplayName = "Situação que não existe é recusada")]
    public void De_SituacaoDesconhecida_Recusa() =>
        FluentActions.Invoking(static () => TextosDaSituacaoNoDocumento.De(default)).Should().Throw<ArgumentOutOfRangeException>();

    private static ConteudoDoDocumentoDoResultado Preenchido()
    {
        VagasDeclaradas vagas = Vagas(1, new("AC", 1), new("LI_EP", 0));
        return Montar(
            Calcular(vagas, Pessoa(Leandro, ComNota(800m)).Escolhendo(CursoA), Pessoa(Marlene, ComNota(600m)).Escolhendo(CursoA),
                Pessoa(Helena, FaltandoARedacao()).Escolhendo(CursoA)),
            vagas);
    }

    private static IEnumerable<string> Propriedades(JsonNode? no) => no switch
    {
        JsonObject objeto => objeto.SelectMany(static propriedade => Propriedades(propriedade.Value).Prepend(propriedade.Key)),
        JsonArray lista => lista.SelectMany(Propriedades),
        _ => [],
    };
}
