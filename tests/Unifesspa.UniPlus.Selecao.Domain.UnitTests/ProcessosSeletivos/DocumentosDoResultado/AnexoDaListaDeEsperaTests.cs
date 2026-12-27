namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.DocumentosDoResultado;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static DocumentoDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.PessoasDeTeste;

public sealed class AnexoDaListaDeEsperaTests
{
    // A ordem de ocupação é AC, LI_EP e LB_Q, diferente da alfabética; as duas últimas têm 0 vagas.
    private static readonly VagasDeclaradas TresModalidades = Vagas(1, new("AC", 1), new("LI_EP", 0), new("LB_Q", 0));

    private static ClassificacaoConcluida QuatroPessoas() => Calcular(
        TresModalidades,
        Pessoa(Leandro, ComNota(900m)).Escolhendo(CursoA),
        Pessoa(Marlene, ComNota(800m)).Concorrendo("LB_Q LI_EP AC").Escolhendo(CursoA),
        Pessoa(Fernanda, ComNota(700m)).Escolhendo(CursoA),
        Pessoa(Helena, ComNota(600m)).Concorrendo("AC LI_EP").Escolhendo(CursoA));

    [Fact(DisplayName = "Cada pessoa e modalidade tem uma linha, por nome e ordem de ocupação, e quem foi classificado não aparece")]
    public void Montar_VariasModalidades_PorNomeEOrdemDeOcupacao() =>
        Montar(QuatroPessoas(), TresModalidades).ListaDeEspera(CursoA)
            .Select(static l => (l.Pessoa.Nome, l.Modalidade[..l.Modalidade.IndexOf(' ', StringComparison.Ordinal)], l.Colocacao)).Should().Equal(
                ("Fernanda Laura Nicole Drumond", "AC", 2),
                ("Helena Bianca Sueli Rezende", "AC", 3),
                ("Helena Bianca Sueli Rezende", "LI_EP", 2),
                ("Marlene Márcia Emily Martins", "AC", 1),
                ("Marlene Márcia Emily Martins", "LI_EP", 1),
                ("Marlene Márcia Emily Martins", "LB_Q", 1));

    [Fact(DisplayName = "A linha da lista de espera traz o número de inscrição e a modalidade com código e nome")]
    public void Montar_Linha_TrazNumeroEModalidade()
    {
        LinhaDaListaDeEspera primeira = Montar(QuatroPessoas(), TresModalidades).ListaDeEspera(CursoA)[0];

        primeira.Pessoa.NumeroInscricao.Should().Be("00000102");
        primeira.Modalidade.Should().Be(TresModalidades.DistribuicaoVagas[0].Modalidades.Single(static m => m.Codigo == "AC").CodigoENome);
    }

    [Fact(DisplayName = "Homônimos são separados pelo número de inscrição")]
    public void Montar_Homonimos_PorNumeroDeInscricao() =>
        NumerosComNomes("Helena Bianca Sueli Rezende", "Helena Bianca Sueli Rezende").Should().Equal("00000105", "00000106");

    [Fact(DisplayName = "A ordem dos nomes ignora o acento: Márcia vem antes de Marlene")]
    public void Montar_NomeAcentuado_OrdemSemAcento() =>
        NumerosComNomes("Marlene Martins", "Márcia Martins").Should().Equal("00000106", "00000105");

    [Fact(DisplayName = "Sem nome publicado, a lista segue o número de inscrição e nenhum nome sai")]
    public void Montar_SemNome_PorNumero()
    {
        IReadOnlyList<LinhaDaListaDeEspera> linhas = Montar(QuatroPessoas(), TresModalidades, new SemNome()).ListaDeEspera(CursoA);

        linhas.Select(static l => l.Pessoa.NumeroInscricao).Should().Equal("00000102", "00000103", "00000103", "00000103", "00000104", "00000104");
        linhas.Should().OnlyContain(static l => l.Pessoa.Nome == null);
    }

    private static IEnumerable<string> NumerosComNomes(string deErick, string deBreno)
    {
        ClassificacaoConcluida resultado = Calcular(
            TresModalidades,
            Pessoa(Leandro, ComNota(900m)).Escolhendo(CursoA),
            Pessoa(Erick, ComNota(600m)).Escolhendo(CursoA),
            Pessoa(Breno, ComNota(700m)).Escolhendo(CursoA));
        DadosDoDocumentoDoResultado dados = Dados(resultado, TresModalidades)
            .Alterando(Erick, inscricao => inscricao with { NomeDeExibicao = deErick })
            .Alterando(Breno, inscricao => inscricao with { NomeDeExibicao = deBreno });

        return ConteudoDoDocumentoDoResultado.Montar(dados).ListaDeEspera(CursoA).Select(static l => l.Pessoa.NumeroInscricao);
    }
}
