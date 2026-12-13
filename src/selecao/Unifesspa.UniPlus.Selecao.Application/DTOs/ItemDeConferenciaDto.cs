namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

/// <summary>Projeção de leitura de um item de conferência da banca.</summary>
/// <param name="Chave">Chave do item, única na banca.</param>
/// <param name="Texto">Texto do item.</param>
/// <param name="ModalidadesDaConvocacao">Códigos das modalidades a que o item se aplica; ausente quando o item vale para toda a banca, vazia quando declara nenhuma.</param>
public sealed record ItemDeConferenciaDto(string Chave, string Texto, IReadOnlyList<string>? ModalidadesDaConvocacao = null);
