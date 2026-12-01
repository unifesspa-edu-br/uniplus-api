namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;

/// <summary>O que o catálogo de dados informa para configurar as opções de um dado no processo.</summary>
/// <param name="OpcoesVemDoProcesso">O dado é categórico e as opções dele são declaradas pelo processo.</param>
/// <param name="AceitaVariosValores">O dado aceita vários valores; só assim admite quantidades de escolhas.</param>
/// <param name="Agregados">Os dados que resumem um grupo repetível cujo dado de membro é este.</param>
/// <param name="Nome">Nome legível do dado no catálogo.</param>
public sealed record DadoDoCatalogoParaOpcoes(bool OpcoesVemDoProcesso, bool AceitaVariosValores, IReadOnlyCollection<string> Agregados, string Nome);
