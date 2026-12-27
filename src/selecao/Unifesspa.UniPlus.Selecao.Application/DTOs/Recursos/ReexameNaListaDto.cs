namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <param name="RecursoId">O recurso.</param>
/// <param name="NumeroInscricao">O número da inscrição.</param>
/// <param name="Nome">O nome de exibição da pessoa candidata; ausente quando não há valor.</param>
/// <param name="Chamada">A chamada da convocação.</param>
/// <param name="Situacao">Em que pé está o reexame da banca.</param>
/// <param name="PrazoEncerradoEm">Quando terminou o prazo do recurso.</param>
/// <param name="Documentos">Quantos documentos a pessoa reenviou para a banca.</param>
/// <param name="ConcluidoEm">A última conclusão; nula enquanto há documento por concluir.</param>
public sealed record ReexameNaListaDto(Guid RecursoId, string NumeroInscricao,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Nome,
    ChamadaDoCadastroDto Chamada, CodigoComRotulo<SituacaoDoReexame> Situacao,
    DateTimeOffset PrazoEncerradoEm, int Documentos, DateTimeOffset? ConcluidoEm)
{
    // A impressão padrão do registro levaria o nome aos logs.
    public override string ToString() => nameof(ReexameNaListaDto);
}
