namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Assinantes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Assinantes.UnidadesDosAssinantesParaTestes;

/// <summary>A conferência de quem assina no instante de emitir o documento da fase.</summary>
public sealed class ConferenciaDosAssinantesNaEmissaoTests
{
    private static Result<AssinantesDaEmissao> Conferir(
        string[] codigos, EstruturaDasUnidadesAtivas estrutura, params PessoaDoCadastroDeAssinantes[] cadastro) =>
        ConferenciaDosAssinantesNaEmissao.Conferir(AssinantesDaFase.Criar(codigos), CoordenadoriaDeEnsino, Cadastro(cadastro), estrutura);

    private static readonly PessoaDoCadastroDeAssinantes Betina = Pessoa("betina", "Betina Fictícia", Cga);
    private static readonly PessoaDoCadastroDeAssinantes Breno = Pessoa("breno", "Breno Fictício", CoordenadoriaDeEnsino);

    [Fact(DisplayName = "Emissão com a lista vazia é recusada")]
    public void ListaVazia_ERecusada() =>
        Conferir([], Estrutura()).Errors.Should().ContainSingle().Which.Error.Code.Should().Be(AssinantesErrorCodes.EmissaoSemAssinantes);

    public static TheoryData<PessoaDoCadastroDeAssinantes?, CausaDoAssinantePulado> QuemNaoPodeAssinar => new()
    {
        { Pessoa("breno", "Breno Fictício", Ceps), CausaDoAssinantePulado.SemAutoridade },
        { Pessoa("breno", "Breno Fictício", CoordenadoriaDeEnsino, ativa: false), CausaDoAssinantePulado.Inativo },
        { Pessoa("breno", "Breno Fictício", CoordenadoriaDeEnsino, aceiteVigente: false), CausaDoAssinantePulado.SemAceiteVigente },
        { null, CausaDoAssinantePulado.NaoCadastrado },
    };

    [Theory(DisplayName = "Quem não pode mais assinar é pulado com a causa, e a outra pessoa mantém a posição dela na lista")]
    [MemberData(nameof(QuemNaoPodeAssinar))]
    public void UmaAptaEUmaNao_PulaQuemNaoPode(PessoaDoCadastroDeAssinantes? breno, CausaDoAssinantePulado causa)
    {
        AssinantesDaEmissao emitidos = Conferir(["breno", "betina"], Estrutura(), breno is null ? [Betina] : [breno, Betina]).Value!;

        emitidos.Posicoes.Should().Equal(new AssinantePulado(1, causa), new AssinanteApto(2, "betina", "Betina Fictícia"));
        emitidos.Aptos.Should().Equal(new AssinanteApto(2, "betina", "Betina Fictícia"));
    }

    [Fact(DisplayName = "A pessoa repetida assina só na primeira posição em que aparece")]
    public void PessoaRepetida_EPuladaNaSegundaPosicao() =>
        Conferir(["betina", "betina"], Estrutura(), Betina).Value!.Posicoes.Should().Equal(
            new AssinanteApto(1, "betina", "Betina Fictícia"), new AssinantePulado(2, CausaDoAssinantePulado.Repetido));

    [Fact(DisplayName = "Quando ninguém da lista pode assinar, a emissão é recusada uma vez, sem o nome nem o código de ninguém")]
    public void NinguemApto_ERecusada()
    {
        Result<AssinantesDaEmissao> resultado = Conferir(["betina", "breno", "ausente"], Estrutura(),
            Pessoa("betina", "Betina Fictícia", Cga, ativa: false), Pessoa("breno", "Breno Fictício", Ceps));

        FieldError recusa = resultado.Errors.Should().ContainSingle().Subject;
        recusa.Error.Code.Should().Be(AssinantesErrorCodes.EmissaoSemAssinantes);
        recusa.Error.Message.Should().NotContainAny("Betina", "Breno", "betina", "breno", "ausente");
    }

    [Fact(DisplayName = "Com uma unidade intermediária inativada depois da configuração, a pessoa ligada a ela não assina")]
    public void UnidadeIntermediariaInativada_DeixaAPessoaSemAutoridade()
    {
        PessoaDoCadastroDeAssinantes naSecao = Pessoa("breno", "Breno Fictício", SecaoDeEditais);

        Result<AssinantesDaEmissao> resultado = ConferenciaDosAssinantesNaEmissao.Conferir(
            AssinantesDaFase.Criar(["breno"]), SubsecaoDeProvas, Cadastro(naSecao), EstruturaSem(SecaoDeEditais));

        resultado.Error!.Code.Should().Be(AssinantesErrorCodes.EmissaoSemAssinantes);
    }

    [Fact(DisplayName = "Emissão aceita devolve os assinantes na ordem da lista, com o nome do cadastro de agora")]
    public void EmissaoAceita_DevolveOsAssinantesNaOrdemDaLista()
    {
        Result<AssinantesDaEmissao> resultado = Conferir(["breno", "betina"], Estrutura(), Betina, Breno);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Aptos.Should().Equal(
            new AssinanteApto(1, "breno", "Breno Fictício"),
            new AssinanteApto(2, "betina", "Betina Fictícia"));
    }

    [Theory(DisplayName = "Os nomes de quem assina, juntos, cabem no campo do ato até 200 caracteres")]
    [InlineData(98, true)]
    [InlineData(99, false)]
    public void NomesJuntos_ConferemOLimiteDoAto(int caracteresDoSegundo, bool aceita)
    {
        // Dois nomes e os dois caracteres que os separam: 100 + 2 + 98 = 200.
        Result<AssinantesDaEmissao> resultado = Conferir(["betina", "breno"], Estrutura(),
            Pessoa("betina", new string('a', 100), Cga), Pessoa("breno", new string('b', caracteresDoSegundo), CoordenadoriaDeEnsino));

        resultado.IsSuccess.Should().Be(aceita);
        if (!aceita)
            resultado.Error!.Code.Should().Be(AssinantesErrorCodes.NomesAcimaDoLimiteDoAto);
    }

    [Fact(DisplayName = "No ato, os nomes vão na ordem da lista, separados por ponto e vírgula")]
    public void NomesNoAto_SaemNaOrdemDaLista() =>
        AssinantesDaEmissao.NomesNoAto(Conferir(["breno", "betina"], Estrutura(), Betina, Breno).Value!.Aptos)
            .Should().Be("Breno Fictício; Betina Fictícia");

    [Fact(DisplayName = "A cópia da emissão não muda quando o cadastro muda depois")]
    public void CopiaDaEmissao_NaoMudaComOCadastro()
    {
        Dictionary<string, PessoaDoCadastroDeAssinantes> cadastro = Cadastro(Betina);
        AssinantesDaEmissao emitidos = ConferenciaDosAssinantesNaEmissao.Conferir(
            AssinantesDaFase.Criar(["betina"]), CoordenadoriaDeEnsino, cadastro, Estrutura()).Value!;

        cadastro["betina"] = Pessoa("betina", "Betina Renomeada", Ceps, ativa: false);

        emitidos.Aptos.Should().Equal(new AssinanteApto(1, "betina", "Betina Fictícia"));
    }

    [Fact(DisplayName = "Com ciclo na hierarquia ninguém pode assinar, e a recusa da emissão diz também do ciclo")]
    public void HierarquiaComCiclo_AcompanhaARecusaDaEmissao()
    {
        Guid primeira = Guid.NewGuid();
        Guid segunda = Guid.NewGuid();
        Guid fora = Guid.NewGuid();
        EstruturaDasUnidadesAtivas estrutura = new([new(primeira, segunda), new(segunda, primeira), new(fora, null)]);

        Result<AssinantesDaEmissao> resultado = ConferenciaDosAssinantesNaEmissao.Conferir(
            AssinantesDaFase.Criar(["betina"]), primeira, Cadastro(Pessoa("betina", "Betina Fictícia", fora)), estrutura);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            (null, AssinantesErrorCodes.EmissaoSemAssinantes), (null, AssinantesErrorCodes.HierarquiaComCiclo));
    }

    [Fact(DisplayName = "A cópia da emissão não deixa recuperar o armazenamento para trocar assinantes")]
    public void CopiaDaEmissao_NaoExpoeOArmazenamentoMutavel()
    {
        AssinantesDaEmissao emitidos = Conferir(["betina"], Estrutura(), Betina).Value!;

        (emitidos.Aptos is IList<AssinanteApto> { IsReadOnly: false }).Should().BeFalse();
        (emitidos.Posicoes is IList<PosicaoDoAssinante> { IsReadOnly: false }).Should().BeFalse();
    }

    [Fact(DisplayName = "A cópia da emissão não existe sem quem assine nem com posição trocada")]
    public void CopiaDaEmissao_SemAptoOuForaDeOrdem_Falha()
    {
        FluentActions.Invoking(() => AssinantesDaEmissao.Criar([new AssinantePulado(1, CausaDoAssinantePulado.Inativo)]))
            .Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => AssinantesDaEmissao.Criar([new AssinanteApto(2, "betina", "Betina Fictícia")]))
            .Should().Throw<ArgumentException>();
    }
}
