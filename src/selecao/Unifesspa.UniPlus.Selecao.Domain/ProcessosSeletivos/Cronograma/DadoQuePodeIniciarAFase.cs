namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;

/// <summary>
/// O dado que pode iniciar uma fase: a fase de origem que ele iniciaria, a versão publicada que se aplica a ele e o
/// instante em que ele passou a contar. A versão aplicável é nula quando a regra não amarra o dado a versão nenhuma: o
/// ato no lugar da fase e a avaliação iniciada na fase valem para a fase pela identidade dela. Para o dado do período, o
/// instante é o maior entre a data declarada e o início da vigência da versão que a declarou.
/// </summary>
public sealed record DadoQuePodeIniciarAFase(Guid TipoFaseOrigemId, FasesDaVersaoPublicada? VersaoAplicavel, DateTimeOffset Instante);
