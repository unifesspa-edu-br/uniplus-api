namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

/// <summary>Uma banca que a unidade cadastrou ou à qual deu nome, sem o que as regras publicadas já dizem dela.</summary>
/// <param name="BancaId">A banca.</param>
/// <param name="BancaDeOrigemId">A banca do edital ao lado da qual a unidade cadastrou esta; nula na que o próprio edital declara.</param>
/// <param name="Nome">O nome que a unidade deu à banca; nulo quando não deu nenhum.</param>
public sealed record BancaNoCadastroDaUnidade(Guid BancaId, Guid? BancaDeOrigemId, string? Nome);
