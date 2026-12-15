namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

/// <summary>
/// Os dados do candidato e as versões de termo que a coleta cita saem sem repetição, de itens, subitens, cálculos e de toda condição
/// que cita dado; o número da versão ilegível não é citado.
/// </summary>
public sealed class CodigosCitadosNaColetaTests
{
    private static readonly IdentificacaoNoDocumento SemIdentificacao = new(null, null, null, null, null, null, null);
    private static readonly JsonElement UmValor = JsonSerializer.SerializeToElement(true);

    private static DeclaracoesDoDocumento Documento(FormularioNoDocumento[]? formularios = null, CalculoNoDocumento[]? calculos = null) =>
        new(SemIdentificacao, []) { Formularios = formularios ?? [], CalculosDosDados = calculos ?? [] };

    private static FormularioNoDocumento Formulario(
        ItemNoDocumento[]? itens = null, GrupoNoDocumento[]? grupos = null, TermoNoDocumento[]? termos = null, PaginaNoDocumento[]? paginas = null) =>
        new(0, "inscricao", "inscricao") { Itens = itens ?? [], Grupos = grupos ?? [], Termos = termos ?? [], Paginas = paginas ?? [] };

    private static IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>> Quando(string codigoDoDado) =>
        [[new CondicaoSobreDadoNoDocumento(codigoDoDado, "IGUAL", UmValor)]];

    private static IReadOnlyList<string> DadosCitados(DeclaracoesDoDocumento documento) =>
        CodigosCitadosNaColeta.Em(documento).DadosDoCandidato;

    [Fact(DisplayName = "O código do dado dos itens e dos cálculos é citado uma vez só, na ordem em que aparece")]
    public void CodigoDoDadoDeItensECalculos_ECitadoUmaVez()
    {
        DeclaracoesDoDocumento documento = Documento(
            [Formulario([new(0, "RENDA_FAMILIAR", "dados", "1"), new(1, "COR_RACA", "dados", "2")])],
            [new(0, "RENDA_PER_CAPITA"), new(1, "RENDA_FAMILIAR")]);

        DadosCitados(documento).Should().Equal("RENDA_FAMILIAR", "COR_RACA", "RENDA_PER_CAPITA");
    }

    [Fact(DisplayName = "Os subitens de um grupo citam o dado como os itens")]
    public void SubitensDoGrupo_CitamODado() =>
        DadosCitados(Documento([Formulario(grupos: [new(0, "dependentes", "dados", "1") { Subitens = [new(0, "IDADE_DO_DEPENDENTE", null, null)] }])]))
            .Should().Equal("IDADE_DO_DEPENDENTE");

    [Fact(DisplayName = "A condição de exibição do item cita o dado, mesmo sem o item citar nenhum")]
    public void CondicaoDeExibicaoDoItem_CitaODado() =>
        DadosCitados(Documento([Formulario([new(0, null, "dados", "1") { Exibicao = Quando("ESTUDOU_EM_ESCOLA_PUBLICA") }])]))
            .Should().Equal("ESTUDOU_EM_ESCOLA_PUBLICA");

    [Fact(DisplayName = "As condições de obrigatoriedade e de impedimento do item citam o dado")]
    public void CondicoesDeObrigatoriedadeEImpedimento_CitamODado() =>
        DadosCitados(Documento([Formulario([new(0, null, "dados", "1")
        {
            Obrigatoriedade = new("QUANDO", Quando("SITUACAO_DE_EMPREGO")),
            Impedimento = new(Quando("IDADE"), "Idade acima do permitido."),
        }])])).Should().Equal("SITUACAO_DE_EMPREGO", "IDADE");

    [Fact(DisplayName = "As entradas condicionais e os dados de uma restrição de valor citam o dado")]
    public void RestricaoDeValor_CitaOsDados() =>
        DadosCitados(Documento([Formulario([new(0, null, "dados", "1")
        {
            Restricoes = [new(0, "OPCOES_PERMITIDAS") { Entradas = [new(Quando("MODALIDADE_ESCOLHIDA"), ["A"])], CodigosDosDados = ["DATA_DE_NASCIMENTO"] }],
        }])])).Should().Equal("DATA_DE_NASCIMENTO", "MODALIDADE_ESCOLHIDA");

    [Fact(DisplayName = "As condições da página, do grupo, do termo e das regras de um cálculo citam o dado")]
    public void CondicoesDePaginaGrupoTermoECalculo_CitamODado()
    {
        DeclaracoesDoDocumento documento = Documento(
            [Formulario(
                grupos: [new(0, "dependentes", "dados", "1") { Exibicao = Quando("TEM_DEPENDENTES"), Obrigatoriedade = new("QUANDO", Quando("TEM_FILHOS")) }],
                termos: [new(0, "consulta", "CONSULTA_DE_DADOS", "1") { Exibicao = Quando("AUTORIZA_CONSULTA"), Obrigatoriedade = new("QUANDO", Quando("MAIOR_DE_IDADE")) }],
                paginas: [new(0, "dados", "COMUM") { Exibicao = Quando("PRIMEIRO_ACESSO") }])],
            [new(0, "RENDA_PER_CAPITA") { Regras = [new(0, "1", Quando("MORA_SOZINHO"))] }]);

        DadosCitados(documento).Should().Equal(
            "PRIMEIRO_ACESSO", "TEM_DEPENDENTES", "TEM_FILHOS", "AUTORIZA_CONSULTA", "MAIOR_DE_IDADE", "RENDA_PER_CAPITA", "MORA_SOZINHO");
    }

    [Fact(DisplayName = "O documento sem formulário e sem cálculo não cita dado nem termo")]
    public void SemColeta_NaoCitaNada()
    {
        CodigosDaColetaCitados citados = CodigosCitadosNaColeta.Em(Documento());

        citados.DadosDoCandidato.Should().BeEmpty();
        citados.VersoesDeTermo.Should().BeEmpty();
    }

    [Fact(DisplayName = "O termo é citado pelo código e pelo número da versão, uma vez só, na ordem em que aparece")]
    public void Termo_ECitadoPeloCodigoEPeloNumero()
    {
        DeclaracoesDoDocumento documento = Documento(
        [
            Formulario(termos: [new(0, "a", "CONSULTA_DE_DADOS", "2"), new(1, "b", "USO_DE_IMAGEM", "1")]),
            new(1, "matricula", "matricula") { Termos = [new(0, "a", "CONSULTA_DE_DADOS", "2")] },
        ]);

        CodigosCitadosNaColeta.Em(documento).VersoesDeTermo.Should().Equal(("CONSULTA_DE_DADOS", 2), ("USO_DE_IMAGEM", 1));
    }

    [Fact(DisplayName = "O termo com número ilegível, ausente ou sem código não é citado, e a recusa fica com o domínio")]
    public void TermoSemNumeroLegivel_NaoECitado()
    {
        DeclaracoesDoDocumento documento = Documento(
            [Formulario(termos:
            [
                new(0, "a", "CONSULTA_DE_DADOS", "dois"),
                new(1, "b", "USO_DE_IMAGEM", "99999999999"),
                new(2, "c", "CONSULTA_DE_DADOS", null),
                new(3, "d", null, "1"),
                new(4, "e", "TERMO_VALIDO", "3"),
            ])]);

        CodigosCitadosNaColeta.Em(documento).VersoesDeTermo.Should().Equal(("TERMO_VALIDO", 3));
    }

    [Fact(DisplayName = "Os códigos da coleta entram nos códigos citados do documento, ao lado dos outros cadastros")]
    public void CodigosDaColeta_EntramNosCodigosCitadosDoDocumento()
    {
        CodigosCitadosPorCadastro codigos = CodigosCitadosNoDocumento.Em(Documento(
            [Formulario([new(0, "COR_RACA", "dados", "1")], termos: [new(0, "a", "CONSULTA_DE_DADOS", "1")])]));

        codigos.DadosDoCandidato.Should().Equal("COR_RACA");
        codigos.VersoesDeTermo.Should().Equal(("CONSULTA_DE_DADOS", 1));
    }
}
