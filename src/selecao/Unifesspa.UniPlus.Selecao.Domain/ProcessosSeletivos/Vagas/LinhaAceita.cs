namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;

public sealed record LinhaAceita(int Indice, string Codigo, IReadOnlyList<ItemAceito> Destinos, bool Completa);
