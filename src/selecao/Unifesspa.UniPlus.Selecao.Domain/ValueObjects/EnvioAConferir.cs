namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Uma convocação com formulário enviado, que pode ter análise à espera de banca.</summary>
public sealed record EnvioAConferir(Guid ProcessoSeletivoId, Guid InscricaoId, Guid ConvocacaoId);
