namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

/// <summary>O resultado do cálculo da classificação do processo inteiro.</summary>
public abstract record ResultadoDaClassificacao;

/// <summary>A classificação de todas as ofertas de curso da versão publicada, na ordem dela, inclusive as que ninguém escolheu.</summary>
public sealed record ClassificacaoCalculada(SituacaoDoPreenchimento Situacao, IReadOnlyList<ClassificacaoDaOferta> Ofertas) : ResultadoDaClassificacao;

/// <summary>Não há classificação: falta a nota de alguma pessoa ou um dado que o desempate compara. Traz todas as faltas encontradas.</summary>
public sealed record ClassificacaoImpedida(
    IReadOnlyList<NotaAusente> NotasAusentes, IReadOnlyList<DesempateImpedido> Desempates) : ResultadoDaClassificacao;
