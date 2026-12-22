namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;

/// <summary>O resultado do cálculo da classificação do processo inteiro.</summary>
public abstract record ResultadoDaClassificacao;

/// <summary>A classificação de todas as ofertas de curso da versão publicada, na ordem dela, inclusive as que ninguém escolheu.</summary>
public abstract record ClassificacaoCalculada(IReadOnlyList<ClassificacaoDaOferta> Ofertas) : ResultadoDaClassificacao
{
    public abstract SituacaoDoPreenchimento Situacao { get; }
}

/// <summary>O cálculo chegou ao fim em todos os cursos. É a única situação em que há lista de espera.</summary>
/// <param name="ListasDeEspera">Uma por oferta, na ordem de <paramref name="Ofertas"/>, inclusive quando ninguém espera vaga nela.</param>
public sealed record ClassificacaoConcluida(
    IReadOnlyList<ClassificacaoDaOferta> Ofertas, IReadOnlyList<ListaDeEsperaMontada> ListasDeEspera) : ClassificacaoCalculada(Ofertas)
{
    public override SituacaoDoPreenchimento Situacao => SituacaoDoPreenchimento.Concluido;
}

/// <summary>
/// Em algum curso, falta decidir quem fica com a última vaga. Nenhuma lista de espera do processo é montada, porque quem perder a disputa
/// entraria numa delas.
/// </summary>
public sealed record ClassificacaoInterrompidaPorEmpate(IReadOnlyList<ClassificacaoDaOferta> Ofertas) : ClassificacaoCalculada(Ofertas)
{
    public override SituacaoDoPreenchimento Situacao => SituacaoDoPreenchimento.InterrompidoPorEmpate;
}

/// <summary>
/// Falta preencher as vagas com quem tem o curso como 2ª opção. Nenhuma lista de espera do processo é montada, porque quem ainda pode
/// receber vaga pela 2ª opção apareceria nela.
/// </summary>
public sealed record ClassificacaoSemPreenchimentoPelaSegundaOpcao(IReadOnlyList<ClassificacaoDaOferta> Ofertas) : ClassificacaoCalculada(Ofertas)
{
    public override SituacaoDoPreenchimento Situacao => SituacaoDoPreenchimento.FaltaPreencherPelaSegundaOpcao;
}

/// <summary>Não há classificação: falta a nota de alguma pessoa ou um dado que o desempate compara. Traz todas as faltas encontradas.</summary>
public sealed record ClassificacaoImpedida(
    IReadOnlyList<NotaAusente> NotasAusentes, IReadOnlyList<DesempateImpedido> Desempates) : ResultadoDaClassificacao;
