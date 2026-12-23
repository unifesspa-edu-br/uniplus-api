namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Assinantes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Assinantes.UnidadesDosAssinantesParaTestes;

/// <summary>A lista de assinantes de uma fase: a ordem que guarda e as recusas de cada posição.</summary>
public sealed class RegrasDosAssinantesTests
{
    private const string CaminhoDaLista = "fases[0].assinantes";

    private static Result Conferir(string[] codigos, Guid? unidadeDaFase, params PessoaDoCadastroDeAssinantes[] cadastro) =>
        ComoResult(RegrasDosAssinantes.Conferir(codigos, unidadeDaFase, Cadastro(cadastro), Estrutura(), CaminhoDaLista, "fases[0]"));

    private static Result ComoResult((List<FieldError> Pessoas, List<FieldError> Autoridade) resultado)
    {
        List<FieldError> causas = [.. resultado.Pessoas, .. resultado.Autoridade];
        return causas.Count == 0 ? Result.Success() : Result.ValidationFailure(causas);
    }

    [Fact(DisplayName = "A lista guarda a ordem declarada: Betina na primeira posição e Breno na segunda")]
    public void Lista_GuardaAOrdemDeclarada()
    {
        AssinantesDaFase lista = AssinantesDaFase.Criar(["betina", "breno"]);

        lista.Codigos.Should().Equal("betina", "breno");
    }

    [Fact(DisplayName = "Mudar a coleção de origem depois não altera a lista criada")]
    public void Lista_NaoAcompanhaAColecaoDeOrigem()
    {
        List<string> origem = ["betina", "breno"];
        AssinantesDaFase lista = AssinantesDaFase.Criar(origem);

        origem.Reverse();

        lista.Codigos.Should().Equal("betina", "breno");
    }

    [Fact(DisplayName = "Lista com pessoas ativas, com aceite e com autoridade pela unidade da fase é aceita")]
    public void ListaConforme_EAceita() =>
        Conferir(
            ["betina", "breno"],
            CoordenadoriaDeEnsino,
            Pessoa("betina", "Betina", CoordenadoriaDeEnsino),
            Pessoa("breno", "Breno", Cga)).IsSuccess.Should().BeTrue();

    [Fact(DisplayName = "A mesma pessoa duas vezes é recusada no caminho da segunda ocorrência")]
    public void PessoaRepetida_ERecusadaNoCaminhoDaSegunda()
    {
        Result resultado = Conferir(["betina", "breno", "betina"], Cga, Pessoa("betina", "Betina", Cga), Pessoa("breno", "Breno", Cga));

        resultado.Errors.Should().ContainSingle()
            .Which.Should().Match<FieldError>(e => e.Field == "fases[0].assinantes[2]" && e.Error.Code == AssinantesErrorCodes.Repetido);
    }

    [Fact(DisplayName = "Pessoa inativa é recusada pela posição, com o código de inativa")]
    public void PessoaInativa_ERecusadaPelaPosicao()
    {
        Result resultado = Conferir(["betina", "breno"], Cga, Pessoa("betina", "Betina", Cga), Pessoa("breno", "Breno", Cga, ativa: false));

        resultado.Errors.Should().ContainSingle()
            .Which.Should().Match<FieldError>(e => e.Field == "fases[0].assinantes[1]" && e.Error.Code == AssinantesErrorCodes.Inativo);
    }

    [Fact(DisplayName = "Pessoa com aceite pendente é recusada pela posição, com o código de sem aceite")]
    public void PessoaComAceitePendente_ERecusada()
    {
        Result resultado = Conferir(["isabella"], Cga, Pessoa("isabella", "Isabella", Cga, aceiteVigente: false));

        resultado.Errors.Should().ContainSingle()
            .Which.Should().Match<FieldError>(e => e.Field == "fases[0].assinantes[0]" && e.Error.Code == AssinantesErrorCodes.SemAceiteVigente);
    }

    [Fact(DisplayName = "Pessoa inativa e sem aceite recebe só a recusa de inativa, a primeira que orienta")]
    public void PessoaInativaESemAceite_RecebeSoAInativa() =>
        Conferir(["breno"], Cga, Pessoa("breno", "Breno", Cga, ativa: false, aceiteVigente: false))
            .Error!.Code.Should().Be(AssinantesErrorCodes.Inativo);

    [Fact(DisplayName = "Pessoa inativa listada duas vezes: a primeira recebe inativa e a segunda, repetida")]
    public void PessoaInativaRepetida_RecebeInativaEDepoisRepetida()
    {
        Result resultado = Conferir(["breno", "breno"], Cga, Pessoa("breno", "Breno", Cga, ativa: false));

        resultado.Errors.Select(e => e.Error.Code).Should().Equal(AssinantesErrorCodes.Inativo, AssinantesErrorCodes.Repetido);
    }

    [Fact(DisplayName = "Pessoa fora do cadastro é recusada com o código próprio de não cadastrada")]
    public void PessoaForaDoCadastro_ERecusada() =>
        Conferir(["desconhecida"], Cga).Error!.Code.Should().Be(AssinantesErrorCodes.NaoCadastrado);

    [Fact(DisplayName = "A recusa de quem o cadastro não reconhece cita a falta do aceite antes da falta de cadastro")]
    public void PessoaNaoReconhecida_MensagemCitaAsDuasCausas() =>
        Conferir(["betina", "desconhecida"], Cga, Pessoa("betina", "Betina", Cga)).Error!.Message.Should().Be(
            "A pessoa da posição 2 ainda não confirmou que aceita ser assinante ou não está no cadastro de assinantes.");

    [Fact(DisplayName = "Pessoa sem autoridade pela unidade da fase é recusada: Caroline, do CEPS, não assina pela CGA")]
    public void PessoaSemAutoridade_ERecusada() =>
        Conferir(["caroline"], Cga, Pessoa("caroline", "Caroline", Ceps))
            .Error!.Code.Should().Be(AssinantesErrorCodes.SemAutoridadePelaUnidadeDaFase);

    [Fact(DisplayName = "Pessoa de unidade acima da fase tem autoridade e pessoa de unidade abaixo não tem")]
    public void Autoridade_ConfereContraAUnidadeDaFase()
    {
        PessoaDoCadastroDeAssinantes acima = Pessoa("isabella", "Isabella", Cga);
        PessoaDoCadastroDeAssinantes abaixo = Pessoa("breno", "Breno", SecaoDeEditais);

        Conferir(["isabella"], CoordenadoriaDeEnsino, acima, abaixo).IsSuccess.Should().BeTrue();
        Conferir(["breno"], CoordenadoriaDeEnsino, acima, abaixo).Error!.Code
            .Should().Be(AssinantesErrorCodes.SemAutoridadePelaUnidadeDaFase);
    }

    [Fact(DisplayName = "Fase sem unidade não acusa falta de autoridade: a falta da unidade é a recusa dela")]
    public void FaseSemUnidade_NaoAcusaFaltaDeAutoridade() =>
        Conferir(["caroline"], unidadeDaFase: null, Pessoa("caroline", "Caroline", Ceps)).IsSuccess.Should().BeTrue();

    [Fact(DisplayName = "A mesma pessoa em fases diferentes é aceita: a repetição vale só dentro da lista")]
    public void MesmaPessoaEmFasesDiferentes_EAceita()
    {
        PessoaDoCadastroDeAssinantes betina = Pessoa("betina", "Betina", Cga);

        Conferir(["betina"], Cga, betina).IsSuccess.Should().BeTrue();
        Conferir(["betina"], CoordenadoriaDeRegistro, betina).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "A mensagem da recusa cita a posição e nunca o código nem o nome da pessoa")]
    public void MensagemDaRecusa_CitaAPosicaoENuncaOCodigoNemONome()
    {
        Result resultado = Conferir(["breno-codigo"], Cga, Pessoa("breno-codigo", "Breno Fictício", Cga, ativa: false));

        string mensagem = resultado.Error!.Message;
        mensagem.Should().Contain("posição 1");
        mensagem.Should().NotContain("Breno").And.NotContain("breno-codigo");
    }

    [Fact(DisplayName = "Hierarquia com ciclo falha com erro explícito, sem recusa de posição")]
    public void HierarquiaComCiclo_FalhaComErroExplicito()
    {
        Guid primeira = Guid.NewGuid();
        Guid segunda = Guid.NewGuid();
        Guid fora = Guid.NewGuid();
        EstruturaDasUnidadesAtivas estrutura = new([new(primeira, segunda), new(segunda, primeira), new(fora, null)]);

        Result resultado = ComoResult(RegrasDosAssinantes.Conferir(
            ["betina"], primeira, Cadastro(Pessoa("betina", "Betina", fora)), estrutura, CaminhoDaLista, "fases[0]"));

        resultado.Errors.Should().ContainSingle()
            .Which.Should().Match<FieldError>(e => e.Field == "fases[0]" && e.Error.Code == AssinantesErrorCodes.HierarquiaComCiclo);
    }

    [Fact]
    public void Conferir_RecusasDePessoaEAutoridade_DevolveNaOrdemDasFamilias()
    {
        Result resultado = Conferir(["sem-autoridade", "ausente", "inativa", "inativa", "sem-aceite"], Cga,
            Pessoa("sem-autoridade", "Pessoa fictícia", Ceps), Pessoa("inativa", "Pessoa fictícia", Cga, ativa: false),
            Pessoa("sem-aceite", "Pessoa fictícia", Cga, aceiteVigente: false));

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("fases[0].assinantes[1]", AssinantesErrorCodes.NaoCadastrado),
            ("fases[0].assinantes[2]", AssinantesErrorCodes.Inativo),
            ("fases[0].assinantes[3]", AssinantesErrorCodes.Repetido),
            ("fases[0].assinantes[4]", AssinantesErrorCodes.SemAceiteVigente),
            ("fases[0].assinantes[0]", AssinantesErrorCodes.SemAutoridadePelaUnidadeDaFase));
    }

    [Fact]
    public void Conferir_CicloEPessoasInaptas_PreservaAsRecusasEApontaAFase()
    {
        Guid unidade = Guid.NewGuid();
        EstruturaDasUnidadesAtivas estrutura = new([new(unidade, unidade)]);
        Result resultado = ComoResult(RegrasDosAssinantes.Conferir(["ausente", "ausente"], unidade,
            Cadastro(), estrutura, CaminhoDaLista, "fases[0]"));

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("fases[0].assinantes[0]", AssinantesErrorCodes.NaoCadastrado),
            ("fases[0].assinantes[1]", AssinantesErrorCodes.Repetido),
            ("fases[0]", AssinantesErrorCodes.HierarquiaComCiclo));
    }

    [Fact(DisplayName = "A lista não deixa recuperar o armazenamento para trocar códigos ou a ordem")]
    public void Lista_NaoExpoeOArmazenamentoMutavel()
    {
        AssinantesDaFase lista = AssinantesDaFase.Criar(["betina", "breno"]);

        (lista.Codigos is string[]).Should().BeFalse();
        (lista.Codigos is IList<string> { IsReadOnly: false }).Should().BeFalse();
    }
}
