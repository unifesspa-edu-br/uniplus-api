namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

/// <summary>Identifica pessoa com participação vigente e envios da convocação, sem rascunhos ou envios de recurso.</summary>
public sealed record PessoaMarcadaNaSessao(Guid InscricaoId, Guid ConvocacaoId, IReadOnlySet<Guid> EnviosDaConvocacao);
