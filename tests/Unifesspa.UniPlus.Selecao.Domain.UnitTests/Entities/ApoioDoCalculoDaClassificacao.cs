namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.PessoasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.ProcessosDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

/// <summary>Os resultados que os testes registram e o registro com autoria, item e entradas conhecidos.</summary>
internal static class ApoioDoCalculoDaClassificacao
{
    internal const int SemVaga = 105;
    internal const int SemEdicaoValida = 106;

    internal static readonly Guid Processo = Identidade(9001);
    internal static readonly Guid Versao = Identidade(9002);
    internal static readonly Guid Etapa = Identidade(9003);
    internal static readonly Guid CursoA = Identidade(1);
    internal static readonly Guid CursoB = Identidade(2);
    internal static readonly string ResumoDeTeste = new('b', 64);
    internal static readonly DateTimeOffset Instante = new(2027, 1, 22, 14, 30, 0, TimeSpan.Zero);

    internal static CalculoDaClassificacao Registrar(ClassificacaoCalculada resultado, int numero = 1, AutoriaDoRegistro? autoria = null) =>
        CalculoDaClassificacao.Registrar(OcorrenciaDoItemDoEdital.Criar(Processo, "resultado-preliminar", 2), numero,
            new(Versao, Etapa, ResumoDeTeste), resultado, autoria ?? new("conta-do-ceps", "Servidora de Teste", Instante));

    /// <summary>
    /// Um curso com o Fator, o remanejamento de uma vaga e a lista de espera. Leandro pede o Fator, Fernanda tem uma edição eliminada,
    /// Marlene tem duas edições de mesma nota, Helena fica com a vaga remanejada, uma pessoa fica sem vaga e outra sem edição válida.
    /// </summary>
    internal static ClassificacaoConcluida Concluida() => Calcular(
        ComFator(OfertasDeTeste.Vagas([new("AC", 2), new("LI_EP", 1), new("LB_Q", 1, "LI_EP", "AC")])),
        Pessoa(Leandro, ComNota(700m)).PedindoOFator(),
        Pessoa(Fernanda, ComRedacao(380m, 900m, 2024), ComNota(800m)).Concorrendo("AC LI_EP"),
        Pessoa(Marlene, ComNota(750m, 2024), ComRedacao(790m, 740m)).Concorrendo("AC LI_EP"),
        Pessoa(Helena, ComNota(720m)).Concorrendo("AC LI_EP"),
        Pessoa(SemVaga, ComNota(650m)).Concorrendo("AC LI_EP"),
        Pessoa(SemEdicaoValida, FaltandoARedacao(2024), SemResultado())).Should().BeOfType<ClassificacaoConcluida>().Which;

    /// <summary>No curso A, Fernanda e Helena empatam em tudo na única vaga da ampla concorrência; no curso B, Leandro tem a vaga dele.</summary>
    internal static ClassificacaoInterrompidaPorEmpate Interrompida()
    {
        DateOnly mesmoDia = new(2001, 5, 6);
        return Calcular(Cursos(1, [new("AC", 1), new("LI_EP", 1)], CursoA, CursoB),
            Pessoa(Fernanda, ComNota(700m)).NascidaEm(mesmoDia).Escolhendo(CursoA), Pessoa(Helena, ComNota(700m)).NascidaEm(mesmoDia).Escolhendo(CursoA),
            Pessoa(Leandro, ComNota(600m)).Escolhendo(CursoB)).Should().BeOfType<ClassificacaoInterrompidaPorEmpate>().Which;
    }

    private static ResultadoDaClassificacao Calcular(VagasDeclaradas vagas, params PessoaNoCalculo[] pessoas) =>
        ClassificacaoDoProcesso.Calcular(RegrasDaClassificacaoDoProcesso.Da(Avaliacao(Corte, Falta).Para(vagas), vagas), pessoas);
}
