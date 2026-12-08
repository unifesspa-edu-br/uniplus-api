namespace Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;

public sealed record VersaoPublicada(Guid ProcessoSeletivoId, int Numero, DateTimeOffset PublicadaEm, string Conteudo);
