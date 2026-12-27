namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>O preenchimento que reúne os documentos de um recurso e guarda o identificador dele, reservado antes da apresentação.</summary>
public sealed record PreenchimentoDoRecurso(Guid Id, Guid InscricaoId, Guid RecursoId);

/// <summary>O que é preciso para reunir os documentos do recurso num preenchimento novo.</summary>
public sealed record NovoPreenchimentoDoRecurso(
    Guid InscricaoId, Guid RecursoId, PrazoDeRecurso Prazo, string FormularioCodigo, string FaseChave, DateTimeOffset Instante);

/// <summary>Os documentos que a pessoa envia num prazo de recurso, tenha ela já apresentado o recurso ou não.</summary>
public interface IDocumentosDoRecurso
{
    /// <summary>A chave que impede dois preenchimentos de recurso da mesma inscrição no mesmo prazo.</summary>
    public const string ChaveDaInscricaoNoPrazo = "ux_preenchimentos_do_formulario_inscricao_prazo";

    /// <summary>A chave que impede dois documentos do mesmo recurso para a mesma exigência.</summary>
    public const string ChaveDoDocumento = "ux_apresentacoes_de_documento_vigente";

    /// <summary>O preenchimento do recurso no prazo; nulo enquanto nenhum documento foi enviado.</summary>
    Task<PreenchimentoDoRecurso?> ObterPreenchimentoAsync(Guid inscricaoId, Guid prazoDeRecursoId, CancellationToken cancellationToken = default);

    Task<PreenchimentoDoRecurso> CriarPreenchimentoAsync(NovoPreenchimentoDoRecurso novo, CancellationToken cancellationToken = default);

    /// <summary>Os documentos do recurso e os arquivos deles, inclusive os retirados que continuam guardados.</summary>
    Task<ArquivosDoRecurso> ListarArquivosAsync(PreenchimentoDoRecurso preenchimento, CancellationToken cancellationToken = default);

    /// <summary>Apaga o documento que ficou sem arquivo; o arquivo retirado dele continua guardado.</summary>
    void RemoverDocumentoSemArquivo(ApresentacaoDeDocumento documento);

    /// <summary>As pessoas que a inscrição tem hoje nos grupos que se repetem, como a composição familiar.</summary>
    Task<IReadOnlySet<(string GrupoCodigo, string MembroId)>> ListarPessoasAsync(Guid inscricaoId, CancellationToken cancellationToken = default);
}
