namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using static ApoioDoCalculoDaClassificacao;
using static ApoioDoParecerDaClassificacao;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.PessoasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.ProcessosDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

public sealed class InscricaoNoCalculoTests
{
    [Fact(DisplayName = "O cálculo guarda uma linha por inscrição, com o sentido e se ela ocupou vaga")]
    public void Registrar_Concluida_UmaLinhaPorInscricao() =>
        Linhas(Registrar(Concluida())).Should().BeEquivalentTo(
        [
            (Leandro, SentidoDoMotivo.Favoravel, true),
            (Fernanda, SentidoDoMotivo.Favoravel, true),
            (Marlene, SentidoDoMotivo.Favoravel, true),
            (Helena, SentidoDoMotivo.Favoravel, true),
            (SemVaga, SentidoDoMotivo.Favoravel, false),
            (SemEdicaoValida, SentidoDoMotivo.Desfavoravel, false),
        ]);

    [Fact(DisplayName = "Quem ocupou vaga na 1ª opção e foi eliminado na 2ª tem uma linha só, favorável e com vaga")]
    public void Registrar_EliminadaSoNaSegundaOpcao_FavoravelComVaga()
    {
        CalculoDaClassificacao calculo = CalculoComDuasOpcoes([Corte],
            Pessoa(Helena, ComNota(700m)).Escolhendo((CursoA, [ComNota(700m)]), (CursoB, [ComRedacao(380m, 900m)])));

        Linhas(calculo).Should().Equal((Helena, SentidoDoMotivo.Favoravel, true));
    }

    [Fact(DisplayName = "Quem foi eliminado em todas as opções tem uma linha só, desfavorável e sem vaga")]
    public void Registrar_EliminadaEmTodasAsOpcoes_DesfavoravelSemVaga()
    {
        CalculoDaClassificacao calculo = CalculoComDuasOpcoes([Corte, Falta],
            Pessoa(Helena, ComRedacao(380m, 900m)).Escolhendo((CursoA, [ComRedacao(380m, 900m)]), (CursoB, [FaltandoARedacao()])));

        Linhas(calculo).Should().Equal((Helena, SentidoDoMotivo.Desfavoravel, false));
    }

    [Fact(DisplayName = "Cada linha guarda o resumo da situação da inscrição no resultado registrado")]
    public void Registrar_Concluida_GuardaOResumoDaSituacao()
    {
        ClassificacaoConcluida resultado = Concluida();

        CalculoDaClassificacao calculo = Registrar(resultado);

        calculo.Inscricoes.ToDictionary(static i => i.InscricaoId, static i => i.ResumoDaSituacao)
            .Should().BeEquivalentTo(ResumoDaSituacaoDaInscricao.De(resultado));
    }

    [Fact(DisplayName = "O cálculo interrompido por empate também guarda uma linha por inscrição, inclusive de quem está na disputa")]
    public void Registrar_Interrompida_GuardaAsInscricoes() =>
        Linhas(Registrar(Interrompida())).Should().BeEquivalentTo(
        [
            (Fernanda, SentidoDoMotivo.Favoravel, false),
            (Helena, SentidoDoMotivo.Favoravel, false),
            (Leandro, SentidoDoMotivo.Favoravel, true),
        ]);

    private static IEnumerable<(int Pessoa, SentidoDoMotivo Sentido, bool TemVaga)> Linhas(CalculoDaClassificacao calculo) =>
        calculo.Inscricoes.Select(static i => (Numero(i.InscricaoId), i.Sentido, i.TemVaga));
}
