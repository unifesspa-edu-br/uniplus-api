namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Declarações opcionais restauradas para uma banca.</summary>
public sealed record DeclaracoesOpcionaisDaBanca(
    DistribuicaoDosCadastrosDaBanca Distribuicao,
    SessaoELiberacaoDaBanca SessaoELiberacao,
    IReadOnlyList<ModalidadeDaConvocacaoCopiada>? Modalidades,
    IReadOnlyList<ItemDeConferencia> Itens,
    bool ImpedeQuemAvaliouDeJulgarORecurso = false);
