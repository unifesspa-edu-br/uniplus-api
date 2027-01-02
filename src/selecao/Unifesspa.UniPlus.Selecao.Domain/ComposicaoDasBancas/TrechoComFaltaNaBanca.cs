namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

public sealed record TrechoComFaltaNaBanca(DateTimeOffset Inicio, DateTimeOffset Fim, FaltaNaBanca Falta);
