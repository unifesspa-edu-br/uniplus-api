namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

/// <summary>O resultado do cálculo da classificação do processo inteiro.</summary>
public abstract record ResultadoDaClassificacao;

/// <summary>A classificação de todas as ofertas de curso da versão publicada, na ordem dela, inclusive as que ninguém escolheu.</summary>
public abstract record ClassificacaoCalculada(IReadOnlyList<ClassificacaoDaOferta> Ofertas) : ResultadoDaClassificacao
{
    public abstract SituacaoDoPreenchimento Situacao { get; }
}

/// <summary>O cálculo chegou ao fim em todos os cursos.</summary>
public sealed record ClassificacaoConcluida(IReadOnlyList<ClassificacaoDaOferta> Ofertas) : ClassificacaoCalculada(Ofertas)
{
    public override SituacaoDoPreenchimento Situacao => SituacaoDoPreenchimento.Concluido;
}

/// <summary>Em algum curso, falta decidir quem fica com a última vaga.</summary>
public sealed record ClassificacaoInterrompidaPorEmpate(IReadOnlyList<ClassificacaoDaOferta> Ofertas) : ClassificacaoCalculada(Ofertas)
{
    public override SituacaoDoPreenchimento Situacao => SituacaoDoPreenchimento.InterrompidoPorEmpate;
}

/// <summary>Falta preencher as vagas com quem tem o curso como 2ª opção.</summary>
public sealed record ClassificacaoSemPreenchimentoPelaSegundaOpcao(IReadOnlyList<ClassificacaoDaOferta> Ofertas) : ClassificacaoCalculada(Ofertas)
{
    public override SituacaoDoPreenchimento Situacao => SituacaoDoPreenchimento.FaltaPreencherPelaSegundaOpcao;
}

/// <summary>Não há classificação: falta a nota de alguma pessoa ou um dado que o desempate compara. Traz todas as faltas encontradas.</summary>
public sealed record ClassificacaoImpedida(
    IReadOnlyList<NotaAusente> NotasAusentes, IReadOnlyList<DesempateImpedido> Desempates) : ResultadoDaClassificacao;
