namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;

/// <summary>O resultado da montagem da lista de espera de uma oferta.</summary>
public abstract record ResultadoDaListaDeEspera;

/// <summary>A lista de espera da oferta.</summary>
/// <param name="Modalidades">Todas as modalidades da oferta, na ordem de ocupação, inclusive as que têm 0 vagas e as que ninguém espera.</param>
public sealed record ListaDeEsperaMontada(Guid OfertaCursoOrigemId, IReadOnlyList<ListaDeEsperaDaModalidade> Modalidades) : ResultadoDaListaDeEspera;

/// <summary>
/// Não há lista, porque há quem tenha duas opções de curso e não tenha indicado em qual quer esperar. Montá-la sem essas pessoas daria a
/// outras uma colocação que ainda pode mudar.
/// </summary>
public sealed record ListaDeEsperaImpedida(IReadOnlyList<Guid> SemCursoDefinido) : ResultadoDaListaDeEspera;
