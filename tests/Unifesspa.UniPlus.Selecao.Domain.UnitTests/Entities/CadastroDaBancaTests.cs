namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class CadastroDaBancaTests
{
    private static readonly DateTimeOffset Instante = new DateTimeOffset(2027, 1, 20, 9, 30, 0, TimeSpan.FromHours(-3)).AddTicks(7);
    private static readonly DateTimeOffset Depois = Instante.AddHours(1);
    private static readonly DateTimeOffset Manha = new(2027, 1, 29, 8, 0, 0, TimeSpan.FromHours(-3));
    private static readonly PessoaDaBanca Autora = new("emissor", "conta-da-unidade", "Fernanda Drumond");
    private static readonly DadosDoCadastroDaBanca Completos = new("Banca A", "Bloco 1, sala 2", [Periodo(1, 0, 4)]);

    [Fact(DisplayName = "O cadastro guarda os dados, o instante em UTC e o registro de quem informou cada dado")]
    public void Cadastrar_DadosValidos_GuardaERegistra()
    {
        IdentidadeDaBanca banca = Cadastrada();

        CadastroDaBanca cadastro = CadastroDaBanca.Cadastrar(banca, Completos, Autora, Instante).Value!;

        (cadastro.Id, cadastro.ProcessoSeletivoId, cadastro.Nome, cadastro.Local).Should().Be((banca.Id, banca.ProcessoSeletivoId, "Banca A", "Bloco 1, sala 2"));
        cadastro.CadastradaEm.Should().Be(new DateTimeOffset(2027, 1, 20, 12, 30, 0, TimeSpan.Zero));
        cadastro.PeriodosDeTrabalho.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { BancaId = banca.Id, NumeroDaChamada = 1, IniciaEm = Manha, TerminaEm = Manha.AddHours(4) });
        cadastro.Alteracoes.Select(static alteracao => (alteracao.Dado, alteracao.ValorAnterior, alteracao.ValorNovo)).Should().Equal(
            (DadoDaBanca.Nome, null, "Banca A"), (DadoDaBanca.Local, null, "Bloco 1, sala 2"),
            (DadoDaBanca.PeriodosDeTrabalho, null, "chamada 1: 2027-01-29T11:00:00Z a 2027-01-29T15:00:00Z"));
        cadastro.Alteracoes.Should().OnlyContain(alteracao => alteracao.BancaId == banca.Id && alteracao.FeitaPorEmissor == Autora.Emissor
            && alteracao.FeitaPorContaId == Autora.ContaId && alteracao.FeitaPorNome == Autora.Nome && alteracao.FeitaEm == cadastro.CadastradaEm);
    }

    [Fact(DisplayName = "Local e períodos são opcionais, e o texto é aparado e sem caractere que não aparece")]
    public void Cadastrar_SoComNome_Aceita()
    {
        CadastroDaBanca cadastro = CadastroDaBanca.Cadastrar(Cadastrada(), new("  Banca\0A\n", " \t ", null), Autora, Instante).Value!;

        (cadastro.Nome, cadastro.Local).Should().Be(("Banca A", null));
        cadastro.PeriodosDeTrabalho.Should().BeEmpty();
        cadastro.Alteracoes.Should().ContainSingle();
    }

    [Theory(DisplayName = "O nome e o local aceitam até o limite da coluna")]
    [InlineData(100, 300, null, null)]
    [InlineData(101, 300, CadastroDaBancaErrorCodes.NomeAcimaDoLimite, "nome")]
    [InlineData(100, 301, CadastroDaBancaErrorCodes.LocalAcimaDoLimite, "local")]
    [InlineData(0, 300, CadastroDaBancaErrorCodes.NomeObrigatorio, "nome")]
    public void Cadastrar_TamanhoDosTextos_ConfereOLimite(int nome, int local, string? codigo, string? campo)
    {
        Result<CadastroDaBanca> resultado = CadastroDaBanca.Cadastrar(Cadastrada(), new(new('n', nome), new('l', local), []), Autora, Instante);

        resultado.Errors.Select(static erro => (erro.Error.Code, erro.Field)).Should().Equal(codigo is null ? [] : [(codigo, campo)]);
    }

    [Fact(DisplayName = "As recusas do nome, do local e dos períodos chegam juntas")]
    public void Cadastrar_VariosProblemas_DevolveTodos()
    {
        DadosDoCadastroDaBanca dados = new(null, new('l', 301),
            [Periodo(1, 0, 4), null, Periodo(1, 5, 5), Periodo(0, 6, 7), new(1, null, Manha), Periodo(2, 3, 5)]);

        CadastroDaBanca.Cadastrar(Cadastrada(), dados, Autora, Instante).Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("nome", CadastroDaBancaErrorCodes.NomeObrigatorio),
            ("local", CadastroDaBancaErrorCodes.LocalAcimaDoLimite),
            ("periodosDeTrabalho[1]", CadastroDaBancaErrorCodes.PeriodoDeTrabalhoInvalido),
            ("periodosDeTrabalho[2]", CadastroDaBancaErrorCodes.PeriodoDeTrabalhoInvalido),
            ("periodosDeTrabalho[3]", CadastroDaBancaErrorCodes.PeriodoDeTrabalhoInvalido),
            ("periodosDeTrabalho[4]", CadastroDaBancaErrorCodes.PeriodoDeTrabalhoInvalido),
            ("periodosDeTrabalho[5]", CadastroDaBancaErrorCodes.PeriodosDeTrabalhoSobrepostos));
    }

    [Theory(DisplayName = "O número da chamada é obrigatório em fase com chamadas e proibido nas outras")]
    [InlineData(true, null, "Informe o número da chamada do período de trabalho.")]
    [InlineData(true, 1, null)]
    [InlineData(false, 1, "A fase não é organizada em chamadas. Retire o número da chamada do período de trabalho.")]
    [InlineData(false, null, null)]
    public void Cadastrar_NumeroDaChamada_SegueAFase(bool comChamadas, int? chamada, string? recusa)
    {
        DadosDoCadastroDaBanca dados = new("Banca A", null, [Periodo(chamada, 0, 4)]) { FaseOrganizadaEmChamadas = comChamadas };

        Result<CadastroDaBanca> resultado = CadastroDaBanca.Cadastrar(Cadastrada(), dados, Autora, Instante);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code, erro.Error.Message)).Should().Equal(
            recusa is null ? [] : [("periodosDeTrabalho[0]", CadastroDaBancaErrorCodes.PeriodoDeTrabalhoInvalido, recusa)]);
    }

    [Fact(DisplayName = "O período contido num anterior mais longo é recusado mesmo com outro entre os dois")]
    public void Cadastrar_PeriodoDentroDeOutroMaisLongo_Recusa()
    {
        DadosDoCadastroDaBanca dados = new("Banca A", null, [Periodo(1, 6, 7), Periodo(1, 0, 8), Periodo(1, 1, 2)]);

        CadastroDaBanca.Cadastrar(Cadastrada(), dados, Autora, Instante).Errors.Select(static erro => erro.Field)
            .Should().Equal("periodosDeTrabalho[0]", "periodosDeTrabalho[2]");
    }

    [Fact(DisplayName = "Um período pode começar quando o anterior termina, e a lista sai em ordem de início")]
    public void Cadastrar_PeriodosEncostados_AceitaEmOrdem()
    {
        CadastroDaBanca cadastro = CadastroDaBanca.Cadastrar(Cadastrada(), new("Banca A", null, [Periodo(null, 4, 8), Periodo(null, 0, 4)]) { FaseOrganizadaEmChamadas = false }, Autora, Instante).Value!;

        cadastro.PeriodosDeTrabalho.Select(static periodo => periodo.IniciaEm).Should().Equal(Manha, Manha.AddHours(4));
        cadastro.Alteracoes.Last().ValorNovo.Should().Be("2027-01-29T11:00:00Z a 2027-01-29T15:00:00Z; 2027-01-29T15:00:00Z a 2027-01-29T19:00:00Z");
    }

    [Fact(DisplayName = "Alterar registra só o que mudou, com o valor de antes, e conserva os períodos repetidos")]
    public void Alterar_ParteDosDados_RegistraSoOQueMudou()
    {
        CadastroDaBanca cadastro = CadastroDaBanca.Cadastrar(Cadastrada(), Completos, Autora, Instante).Value!;
        PeriodoDeTrabalhoDaBanca mantido = cadastro.PeriodosDeTrabalho.Single();

        cadastro.Alterar(Completos with { Local = null, PeriodosDeTrabalho = [Periodo(1, 0, 4), Periodo(1, 6, 8)] }, Autora, Depois).IsSuccess.Should().BeTrue();

        cadastro.PeriodosDeTrabalho.Should().HaveCount(2).And.Contain(mantido);
        cadastro.Alteracoes.Skip(3).Select(static alteracao => (alteracao.Dado, alteracao.ValorAnterior)).Should().Equal(
            (DadoDaBanca.Local, "Bloco 1, sala 2"), (DadoDaBanca.PeriodosDeTrabalho, "chamada 1: 2027-01-29T11:00:00Z a 2027-01-29T15:00:00Z"));
    }

    [Fact(DisplayName = "Repetir o cadastro não muda nem registra nada")]
    public void Alterar_MesmosDados_NaoRegistra()
    {
        CadastroDaBanca cadastro = CadastroDaBanca.Cadastrar(Cadastrada(), Completos, Autora, Instante).Value!;
        PeriodoDeTrabalhoDaBanca periodo = cadastro.PeriodosDeTrabalho.Single();

        cadastro.Alterar(Completos, Autora, Depois).IsSuccess.Should().BeTrue();

        cadastro.Alteracoes.Should().HaveCount(3);
        cadastro.PeriodosDeTrabalho.Should().ContainSingle().Which.Should().BeSameAs(periodo);
    }

    [Fact(DisplayName = "A alteração recusada não muda o cadastro")]
    public void Alterar_Recusada_NaoMuda()
    {
        CadastroDaBanca cadastro = CadastroDaBanca.Cadastrar(Cadastrada(), Completos, Autora, Instante).Value!;

        cadastro.Alterar(new("Banca B", null, [Periodo(1, 4, 0)]), Autora, Depois).IsFailure.Should().BeTrue();

        (cadastro.Nome, cadastro.Local).Should().Be(("Banca A", "Bloco 1, sala 2"));
        cadastro.Alteracoes.Should().HaveCount(3);
        cadastro.PeriodosDeTrabalho.Should().ContainSingle();
    }

    [Fact(DisplayName = "A banca encerrada não muda nem se encerra de novo, e a recusa vem sozinha")]
    public void BancaEncerrada_NaoMuda()
    {
        CadastroDaBanca cadastro = CadastroDaBanca.Cadastrar(Cadastrada(), Completos, Autora, Instante).Value!;
        cadastro.Encerrar(Autora, Depois).IsSuccess.Should().BeTrue();

        Result[] recusas = [cadastro.Alterar(new(null, null, null), Autora, Depois), cadastro.Encerrar(new("emissor", "outra"), Depois.AddHours(1))];

        recusas.Should().AllSatisfy(static recusa => recusa.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(CadastroDaBancaErrorCodes.BancaEncerrada));
        cadastro.EstaEncerrada().Should().BeTrue();
        cadastro.EncerradaEm.Should().Be(new DateTimeOffset(2027, 1, 20, 13, 30, 0, TimeSpan.Zero));
        (cadastro.EncerradaPorEmissor, cadastro.EncerradaPorContaId).Should().Be((Autora.Emissor, Autora.ContaId));
    }

    [Fact(DisplayName = "A banca do edital ganha cadastro sem instante de cadastramento e pode ser encerrada sem nome")]
    public void AbrirParaDeclarada_EncerraSemNome()
    {
        IdentidadeDaBanca banca = IdentidadesDasBancasDeTeste.Declarada();
        CadastroDaBanca cadastro = CadastroDaBanca.AbrirParaDeclarada(banca);

        cadastro.Encerrar(Autora, Instante).IsSuccess.Should().BeTrue();

        (cadastro.Id, cadastro.ProcessoSeletivoId, cadastro.CadastradaEm, cadastro.Nome).Should().Be((banca.Id, banca.ProcessoSeletivoId, null, null));
        cadastro.Alteracoes.Should().BeEmpty();
    }

    [Fact(DisplayName = "Cada forma de criar o cadastro só serve para a sua banca")]
    public void Criar_BancaTrocada_Lanca()
    {
        FluentActions.Invoking(static () => CadastroDaBanca.Cadastrar(IdentidadesDasBancasDeTeste.Declarada(), Completos, Autora, Instante))
            .Should().Throw<ArgumentException>().WithParameterName("banca");
        FluentActions.Invoking(static () => CadastroDaBanca.AbrirParaDeclarada(Cadastrada())).Should().Throw<ArgumentException>().WithParameterName("banca");
    }

    private static IdentidadeDaBanca Cadastrada() => IdentidadeDaBanca.CadastrarAoLadoDe(IdentidadesDasBancasDeTeste.Declarada());

    private static PeriodoDeTrabalhoInformado Periodo(int? chamada, int horaInicial, int horaFinal) =>
        new(chamada, Manha.AddHours(horaInicial), Manha.AddHours(horaFinal));
}
