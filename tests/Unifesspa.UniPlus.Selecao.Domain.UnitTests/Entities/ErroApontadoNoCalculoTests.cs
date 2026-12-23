namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static ApoioDoCalculoDaClassificacao;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.PessoasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

public sealed class ErroApontadoNoCalculoTests
{
    private static readonly Guid Banca = Identidade(9201);
    private static readonly AutoriaDoRegistro Autoria = new("conta-da-banca", "Avaliador de Teste", Instante);
    private static readonly TextoSensivelCifrado Texto = TextoSensivelCifrado.Reidratar([1, 2, 3]);
    private static readonly CalculoDaClassificacao Calculo = ApoioDoCalculoDaClassificacao.Registrar(Concluida());

    [Fact(DisplayName = "O erro do cálculo inteiro guarda o cálculo, a banca, o texto e a autoria, sem pessoa nem curso")]
    public void Registrar_CalculoInteiro_GuardaTudo()
    {
        ErroApontadoNoCalculo erro = ErroApontadoNoCalculo.Registrar(Calculo, Banca, null, Texto, Autoria);

        erro.Id.Should().NotBeEmpty();
        (erro.ProcessoSeletivoId, erro.BancaId, erro.CalculoId).Should().Be((Processo, Banca, Calculo.Id));
        (erro.ItemDoEdital, erro.CicloDoItem).Should().Be((Calculo.ItemDoEdital, Calculo.CicloDoItem));
        (erro.InscricaoId, erro.OfertaCursoOrigemId).Should().Be(((Guid?)null, (Guid?)null));
        erro.TextoDoErro.Should().BeSameAs(Texto);
        (erro.ApontadoPorConta, erro.ApontadoPorNome, erro.ApontadoEm).Should().Be(("conta-da-banca", "Avaliador de Teste", Instante));
    }

    [Fact(DisplayName = "O erro de uma pessoa guarda a inscrição e o curso em que ela participa do cálculo")]
    public void Registrar_PessoaQueParticipa_GuardaAPessoaNoCurso()
    {
        PessoaNoCurso pessoa = NoCalculo(Fernanda);

        ErroApontadoNoCalculo erro = ErroApontadoNoCalculo.Registrar(Calculo, Banca, pessoa, Texto, Autoria);

        (erro.InscricaoId, erro.OfertaCursoOrigemId).Should().Be(((Guid?)pessoa.InscricaoId, (Guid?)pessoa.OfertaCursoOrigemId));
    }

    [Theory(DisplayName = "Só participa do cálculo a inscrição naquele curso")]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Registrar_PessoaQueNaoParticipa_LancaExcecao(bool outraInscricao, bool outroCurso)
    {
        PessoaNoCurso pessoa = NoCalculo(Fernanda);
        PessoaNoCurso fora = new(
            outraInscricao ? Identidade(9202) : pessoa.InscricaoId, outroCurso ? Identidade(9203) : pessoa.OfertaCursoOrigemId);

        Calculo.Participa(fora).Should().BeFalse();
        FluentActions.Invoking(() => ErroApontadoNoCalculo.Registrar(Calculo, Banca, fora, Texto, Autoria)).Should().Throw<ArgumentException>();
    }

    [Fact(DisplayName = "Sem banca ou sem o instante não há registro")]
    public void Registrar_SemDadoObrigatorio_LancaExcecao()
    {
        FluentActions.Invoking(() => ErroApontadoNoCalculo.Registrar(Calculo, Guid.Empty, null, Texto, Autoria))
            .Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => ErroApontadoNoCalculo.Registrar(Calculo, Banca, null, Texto, new AutoriaDoRegistro("conta-da-banca", null, default)))
            .Should().Throw<ArgumentException>();
    }

    private static PessoaNoCurso NoCalculo(int pessoa) => new(Identidade(pessoa), Calculo.Participacoes(pessoa)[0].OfertaCursoOrigemId);
}
