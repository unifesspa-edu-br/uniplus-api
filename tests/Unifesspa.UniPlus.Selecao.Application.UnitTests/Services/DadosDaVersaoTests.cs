namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

/// <summary>Os dados congelados respondem qual grupo abriga um identificador e qual proteção o nome tem.</summary>
public sealed class DadosDaVersaoTests
{
    [Fact(DisplayName = "O mesmo dado identificador em dois grupos repetíveis aparece nos dois, para a ocorrência escolher o grupo")]
    public void Identificadores_DadoEmDoisGrupos_DevolveOsDois()
    {
        DadosDaVersao dados = new(
            new Dictionary<string, DadoDoProcesso>(),
            [Grupo("COMPOSICAO_FAMILIAR", Dado("RG_NUMERO", ClassificacaoDeProtecao.Identificador)), Grupo("RESPONSAVEIS", Dado("RG_NUMERO", ClassificacaoDeProtecao.Identificador))],
            new Dictionary<string, DadoDoProcesso>(),
            new Dictionary<string, string>());

        dados.Identificadores("RG_NUMERO", emGrupo: true).Select(static c => c.GrupoCodigo).Should().Equal("COMPOSICAO_FAMILIAR", "RESPONSAVEIS");
    }

    [Fact(DisplayName = "O dado na raiz e num grupo: com ocorrência só o grupo, sem ocorrência só a raiz")]
    public void Identificadores_RaizEGrupo_EscolhePelaOcorrencia()
    {
        DadosDaVersao dados = new(
            new Dictionary<string, DadoDoProcesso> { ["RG_NUMERO"] = Dado("RG_NUMERO", ClassificacaoDeProtecao.Identificador) },
            [Grupo("COMPOSICAO_FAMILIAR", Dado("RG_NUMERO", ClassificacaoDeProtecao.Identificador))],
            new Dictionary<string, DadoDoProcesso>(),
            new Dictionary<string, string>());

        dados.Identificadores("RG_NUMERO", emGrupo: true).Select(static c => c.GrupoCodigo).Should().Equal("COMPOSICAO_FAMILIAR");
        dados.Identificadores("RG_NUMERO", emGrupo: false).Select(static c => c.GrupoCodigo).Should().Equal((string?)null);
    }

    [Fact(DisplayName = "O dado que não é identificador não é revelável")]
    public void Identificadores_DadoNaoIdentificador_Vazio()
    {
        DadosDaVersao dados = new(
            new Dictionary<string, DadoDoProcesso> { ["NOME"] = Dado("NOME", ClassificacaoDeProtecao.Pessoal) },
            [],
            new Dictionary<string, DadoDoProcesso>(),
            new Dictionary<string, string>());

        dados.Identificadores("NOME", emGrupo: false).Should().BeEmpty();
    }

    [Fact(DisplayName = "O nome vale pela classificação mais alta entre o civil e o social")]
    public void ClassificacaoDoNome_MaisAltaDosDois()
    {
        DadosDaVersao dados = Nomes(("NOME", ClassificacaoDeProtecao.Pessoal), ("NOME_SOCIAL", ClassificacaoDeProtecao.Sensivel));

        dados.ClassificacaoDoNome().Should().Be(ClassificacaoDeProtecao.Sensivel);
    }

    [Fact(DisplayName = "O nome sem classificação resolvida ou ausente da versão vale como sensível")]
    public void ClassificacaoDoNome_NaoResolvido_Sensivel()
    {
        Nomes(("NOME", default(ClassificacaoDeProtecao))).ClassificacaoDoNome().Should().Be(ClassificacaoDeProtecao.Sensivel);
        Nomes().ClassificacaoDoNome().Should().Be(ClassificacaoDeProtecao.Sensivel);
    }

    [Theory]
    [InlineData("situacao")]
    [InlineData(" SITUACAO")]
    [InlineData("DESCONHECIDO")]
    public void De_ComponenteCongeladoDesconhecido_LancaExcecao(string componente)
    {
        DadoDerivadoCongelado derivado = new("DADO", "Dado", "Descrição", componente, TipoDoDado.Texto,
            QuantidadeDeValores.ValorUnico, "PESSOAL", "BASE", "Finalidade");
        EnvelopeReidratado envelope = ComprovanteDeTeste.Envelope(derivados: new Dictionary<string, DadoDerivadoCongelado> { ["DADO"] = derivado });

        FluentActions.Invoking(() => DadosDaVersao.De(envelope)).Should().Throw<ArgumentException>();
    }

    [Fact(DisplayName = "Os dados de todos os formulários obrigatórios da fase de inscrição entram na versão; os do formulário facultativo, não")]
    public void De_VariosFormulariosDaInscricao_UneOsDadosDosObrigatorios()
    {
        EnvelopeReidratado envelope = FormularioDaInscricaoDeTeste.EnvelopeCom(
            new("INSCRICAO", Obrigatorio: true, ["NOME", "CPF"], []),
            new("COMPLEMENTO_DA_INSCRICAO", Obrigatorio: true, ["ESCOLA"], []),
            new("SOLICITACAO_DE_ISENCAO", Obrigatorio: false, ["RENDA"], []));

        DadosDaVersao dados = DadosDaVersao.De(envelope);

        dados.Coletados.Keys.Should().BeEquivalentTo("NOME", "CPF", "ESCOLA");
    }

    [Fact(DisplayName = "O título da seção de mesmo código vem do primeiro formulário da inscrição, em ordem de código")]
    public void De_SecaoComOMesmoCodigoEmDoisFormularios_TituloDoPrimeiroEmOrdemDeCodigo()
    {
        EnvelopeReidratado envelope = FormularioDaInscricaoDeTeste.EnvelopeCom(
            new("INSCRICAO", Obrigatorio: true, ["NOME"], []),
            new("COMPLEMENTO_DA_INSCRICAO", Obrigatorio: true, ["ESCOLA"], []));

        DadosDaVersao dados = DadosDaVersao.De(envelope);

        dados.TitulosDasSecoes["DADOS"].Should().Be("Dados do formulário COMPLEMENTO_DA_INSCRICAO");
    }

    [Fact(DisplayName = "Sem formulário obrigatório na fase de inscrição, a versão não tem dado coletado")]
    public void De_SemFormularioDaInscricao_SemDadosColetados()
    {
        EnvelopeReidratado envelope = FormularioDaInscricaoDeTeste.EnvelopeCom(new FormularioDaInscricaoDeTeste("SOLICITACAO_DE_ISENCAO", Obrigatorio: false, ["RENDA"], []));

        DadosDaVersao.De(envelope).Coletados.Should().BeEmpty();
    }

    private static DadosDaVersao Nomes(params (string Codigo, ClassificacaoDeProtecao Classificacao)[] nomes) => new(
        nomes.ToDictionary(static n => n.Codigo, static n => Dado(n.Codigo, n.Classificacao)),
        [],
        new Dictionary<string, DadoDoProcesso>(),
        new Dictionary<string, string>());

    private static GrupoDoProcesso Grupo(string codigo, DadoDoProcesso membro) =>
        new(codigo, codigo, null, 0, new Dictionary<string, DadoDoProcesso> { [membro.Codigo] = membro }, IncluiCandidato: false);

    private static DadoDoProcesso Dado(string codigo, ClassificacaoDeProtecao classificacao) => new(
        codigo, codigo, codigo, FormaDoValorDoItem.Texto, null, classificacao, null, null, 0,
        new Dictionary<string, string>(), EhCpf: false);
}
