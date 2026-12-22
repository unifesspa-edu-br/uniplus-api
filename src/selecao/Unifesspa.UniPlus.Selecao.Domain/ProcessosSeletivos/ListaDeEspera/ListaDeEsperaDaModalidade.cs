namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;

/// <summary>Quem espera vaga numa modalidade da oferta, da primeira à última colocação.</summary>
public sealed record ListaDeEsperaDaModalidade(string Modalidade, IReadOnlyList<ColocacaoNaListaDeEspera> Colocacoes);
