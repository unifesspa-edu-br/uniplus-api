namespace Unifesspa.UniPlus.Configuracao.Contracts;

public sealed record IdentificacaoAtualDaOferta(Guid OfertaId, Guid CursoId, string CursoCodigo, CampusDaOferta? Campus);
