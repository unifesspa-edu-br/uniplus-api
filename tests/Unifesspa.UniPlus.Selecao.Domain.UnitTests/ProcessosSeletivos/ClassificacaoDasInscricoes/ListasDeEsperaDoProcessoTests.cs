namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ListaDeEspera;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;

using static PessoasDeTeste;
using static ProcessosDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

/// <summary>Quando a classificação do processo traz a lista de espera e quem está nela. Dois cursos, com as mesmas vagas.</summary>
public sealed class ListasDeEsperaDoProcessoTests
{
    private static readonly Guid CursoA = Identidade(1);
    private static readonly Guid CursoB = Identidade(2);
    private static readonly Linha[] UmaVaga = [new("AC", 1)];
    private static readonly Linha[] DuasModalidades = [new("AC", 1), new("LI_EP", 0)];
    private static readonly DateOnly MesmoDia = new(2001, 5, 6);

    private static readonly PessoaNoCalculo FernandaComVaga = Pessoa(Fernanda, ComNota(800m)).Escolhendo(CursoA);
    private static readonly PessoaNoCalculo MarleneEmpatada = Pessoa(Marlene, ComNota(700m)).NascidaEm(MesmoDia).Escolhendo(CursoA);
    private static readonly PessoaNoCalculo HelenaEmpatada = Pessoa(Helena, ComNota(700m)).NascidaEm(MesmoDia).Escolhendo(CursoA);

    [Theory(DisplayName = "Com duas opções, ou com o número não declarado, não há lista de espera, mesmo com o curso completo")]
    [InlineData(2)]
    [InlineData(null)]
    public void Calcular_SemUmaUnicaOpcao_NaoMontaLista(int? opcoes) =>
        Calcular(opcoes, UmaVaga, FernandaComVaga, HelenaEmpatada).Should().BeOfType<ClassificacaoSemPreenchimentoPelaSegundaOpcao>();

    [Fact(DisplayName = "Com duas opções e empate na última vaga, prevalece a falta da 2ª opção, e a disputa continua visível")]
    public void Calcular_DuasOpcoesComEmpate_NaoMontaLista() =>
        Calcular(2, UmaVaga, MarleneEmpatada, HelenaEmpatada).Should().BeOfType<ClassificacaoSemPreenchimentoPelaSegundaOpcao>()
            .Which.Ofertas[0].Disputa.Should().NotBeNull();

    [Fact(DisplayName = "O empate na última vaga de um curso impede a lista também no curso que ficou completo")]
    public void Calcular_EmpateEmUmCurso_NaoMontaListaDeNenhum() =>
        Calcular(1, UmaVaga, MarleneEmpatada, HelenaEmpatada, FernandaComVaga.Escolhendo(CursoB), Pessoa(Leandro, ComNota(600m)).Escolhendo(CursoB))
            .Should().BeOfType<ClassificacaoInterrompidaPorEmpate>().Which.Ofertas[1].Disputa.Should().BeNull();

    [Fact(DisplayName = "Com uma opção e sem empate, quem ficou sem vaga espera, e o curso sem inscrição tem a lista vazia em cada modalidade")]
    public void Calcular_UmaOpcaoSemEmpate_MontaAListaDeCadaCurso()
    {
        IReadOnlyList<ListaDeEsperaMontada> listas = Concluida(DuasModalidades, FernandaComVaga, HelenaEmpatada.Concorrendo("AC LI_EP")).ListasDeEspera;

        listas.Select(static lista => lista.OfertaCursoOrigemId).Should().Equal(CursoA, CursoB);
        ListasDeTeste.Listas(listas[0]).Should().Equal(("AC", $"{Helena}"), ("LI_EP", $"{Helena}"));
        ListasDeTeste.Listas(listas[1]).Should().Equal(("AC", ""), ("LI_EP", ""));
    }

    [Fact(DisplayName = "O empate só entre quem não tem vaga não impede a lista, que guarda a marca do empate")]
    public void Calcular_EmpateSemVagaEmDisputa_MontaALista() =>
        Concluida(UmaVaga, FernandaComVaga, HelenaEmpatada, MarleneEmpatada).ListasDeEspera[0].Modalidades.Single().Colocacoes.Should().Equal(
            new ColocacaoNaListaDeEspera(1, Identidade(Marlene), 1), new(2, Identidade(Helena), 1));

    [Theory(DisplayName = "Inscrição com duas opções em processo de uma só interrompe o cálculo, tenha ela vaga ou não")]
    [InlineData(900)]
    [InlineData(700)]
    public void Calcular_InscricaoComOpcaoAMais_Lanca(int nota)
    {
        Action calcular = () => Calcular(1, UmaVaga, FernandaComVaga, Pessoa(Helena, ComNota(nota)).Escolhendo(CursoA, CursoB));

        calcular.Should().Throw<InvalidOperationException>().WithMessage("*tem duas opções de curso, e o processo admite uma*");
    }

    private static ClassificacaoConcluida Concluida(Linha[] linhas, params PessoaNoCalculo[] pessoas) =>
        Calcular(1, linhas, pessoas).Should().BeOfType<ClassificacaoConcluida>().Which;

    private static ResultadoDaClassificacao Calcular(int? opcoes, Linha[] linhas, params PessoaNoCalculo[] pessoas) =>
        ClassificacaoDoProcesso.Calcular(RegrasDaClassificacaoDoProcesso.Da(Avaliacao(Corte, Falta), Cursos(opcoes, linhas, CursoA, CursoB)), pessoas);
}
