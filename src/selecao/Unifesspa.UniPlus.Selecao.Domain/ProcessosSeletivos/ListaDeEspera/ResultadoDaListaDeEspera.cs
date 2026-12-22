namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;

/// <summary>O resultado da montagem da lista de espera de uma oferta.</summary>
public abstract record ResultadoDaListaDeEspera;

/// <summary>A lista de espera da oferta.</summary>
/// <param name="Modalidades">Todas as modalidades da oferta, na ordem de ocupação, inclusive as que têm 0 vagas e as que ninguém espera.</param>
public sealed record ListaDeEsperaMontada(Guid OfertaCursoOrigemId, IReadOnlyList<ListaDeEsperaDaModalidade> Modalidades) : ResultadoDaListaDeEspera;

/// <summary>
/// Não há lista, porque falta uma definição da instituição sobre as pessoas indicadas. Montá-la sem elas daria a outras pessoas uma
/// colocação que ainda pode mudar.
/// </summary>
/// <param name="SemCursoDefinido">Quem tem duas opções de curso e não indicou em qual quer ficar na lista.</param>
/// <param name="DeSegundaOpcao">
/// Quem tem o curso como 2ª opção, quando a lista reúne também pessoas que o têm como 1ª; vazio quando todas são da mesma opção.
/// </param>
public sealed record ListaDeEsperaImpedida(IReadOnlyList<Guid> SemCursoDefinido, IReadOnlyList<Guid> DeSegundaOpcao) : ResultadoDaListaDeEspera;
