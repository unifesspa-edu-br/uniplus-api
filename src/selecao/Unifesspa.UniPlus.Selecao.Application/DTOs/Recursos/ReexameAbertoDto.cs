namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>O que a banca reexamina num recurso, com a mesma identificação da pessoa candidata do cadastro aberto.</summary>
public sealed record ReexameAbertoDto(Guid RecursoId, string NumeroInscricao, CodigoComRotulo<SituacaoDoReexame> Situacao)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Nome { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? NomeCivil { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? NomeSocial { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Cpf { get; init; }

    /// <summary>A última conclusão; ausente enquanto há documento por concluir.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTimeOffset? ConcluidoEm { get; init; }

    /// <summary>Os documentos reenviados para a banca, na ordem do cadastro.</summary>
    public required IReadOnlyList<ItemDoReexameDto> Itens { get; init; }

    /// <summary>As respostas que dispensaram documentos, com o mesmo conteúdo da análise; vazia quando nenhuma dispensou e ausente enquanto não se sabe se a pessoa passa pela etapa.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<RespostaQueDispensouDto>? RespostasQueDispensaram { get; init; }

    /// <summary>Os motivos que o edital da chamada dá à banca.</summary>
    public required IReadOnlyList<MotivoParaDecidirDto> Motivos { get; init; }

    /// <summary>
    /// O que impede agora quem consulta de concluir o reexame, com os códigos e as mensagens que a conclusão daria. Serve para avisar
    /// antes: quem decide é a conclusão.
    /// </summary>
    public required IReadOnlyList<ImpedimentoDoParecerDto> Impedimentos { get; init; }

    public bool PodeConcluir => Impedimentos.Count == 0;

    // A impressão padrão do registro levaria o nome e o CPF aos logs.
    public override string ToString() => nameof(ReexameAbertoDto);
}
