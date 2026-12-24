namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;

/// <summary>O resultado do cálculo da classificação do processo inteiro.</summary>
public abstract record ResultadoDaClassificacao;

/// <summary>A classificação de todas as ofertas de curso da versão publicada, na ordem dela, inclusive as que ninguém escolheu.</summary>
public abstract record ClassificacaoCalculada(IReadOnlyList<ClassificacaoDaOferta> Ofertas) : ResultadoDaClassificacao
{
    public abstract SituacaoDoCalculo Situacao { get; }

    /// <param name="situacoes">A situação da mesma inscrição em cada oferta de curso em que participa.</param>
    public static bool EliminadaEmTodosOsCursos(IEnumerable<SituacaoDaParticipacao> situacoes) =>
        situacoes.All(static situacao => situacao == SituacaoDaParticipacao.Eliminada);
}

/// <summary>O cálculo chegou ao fim em todos os cursos. É a única situação em que há lista de espera.</summary>
/// <param name="ListasDeEspera">Uma por oferta, na ordem de <paramref name="Ofertas"/>, inclusive quando ninguém espera vaga nela.</param>
public sealed record ClassificacaoConcluida(
    IReadOnlyList<ClassificacaoDaOferta> Ofertas, IReadOnlyList<ListaDeEsperaMontada> ListasDeEspera) : ClassificacaoCalculada(Ofertas)
{
    public override SituacaoDoCalculo Situacao => SituacaoDoCalculo.Concluido;
}

/// <summary>
/// Em algum curso, falta decidir quem fica com a última vaga. Nenhuma lista de espera do processo é montada, porque quem perder a disputa
/// entraria numa delas.
/// </summary>
public sealed record ClassificacaoInterrompidaPorEmpate(IReadOnlyList<ClassificacaoDaOferta> Ofertas) : ClassificacaoCalculada(Ofertas)
{
    public override SituacaoDoCalculo Situacao => SituacaoDoCalculo.InterrompidoPorEmpate;
}

/// <summary>
/// Não há classificação: falta a nota de alguma pessoa, um dado que o desempate compara ou o curso em que alguém espera vaga. Traz todas
/// as faltas encontradas.
/// </summary>
/// <param name="SemCursoDaListaDeEspera">
/// As inscrições com duas opções de curso, sem vaga em nenhuma e sem a indicação do curso da lista de espera. Só se conhecem depois de
/// ocupadas as vagas; por isso, nunca aparecem com as outras faltas.
/// </param>
public sealed record ClassificacaoImpedida(
    IReadOnlyList<NotaAusente> NotasAusentes, IReadOnlyList<DesempateImpedido> Desempates, IReadOnlyList<Guid> SemCursoDaListaDeEspera) : ResultadoDaClassificacao;
