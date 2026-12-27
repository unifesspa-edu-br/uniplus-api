namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A quem cada documento do recurso se refere, para a banca. A própria pessoa candidata vem pelos nomes do comprovante da
/// inscrição que o recurso guarda; o nome civil e o social, separados, só no recurso contra o resultado de uma chamada. O
/// integrante da família vem como o comprovante do recurso o chama, sem nome nem CPF.
/// </summary>
public sealed class PessoasDosDocumentosDoRecurso(
    IComprovanteDaInscricaoRepository comprovantes, DocumentosAReenviarDaPessoa aReenviar, IntegrantesDaFamiliaNaChamada integrantes)
{
    /// <summary>A pessoa de cada documento da versão; sem documento, nada se lê.</summary>
    internal async Task<Func<DocumentoNoRecurso, PessoaDoDocumentoNoRecursoDto?>> LerAsync(
        RecursoReunido reunido, CancellationToken cancellationToken)
    {
        if (reunido.Versao.Conteudo.Documentos.Count == 0) { return static _ => null; }

        PessoaDoDocumentoNoRecursoDto? candidata = await CandidataAsync(reunido, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<(string Grupo, string OcorrenciaId), string> titulos = await integrantes.TitulosDaVersaoAsync(
            aReenviar, reunido.Resultado, reunido.Recurso.InscricaoId, reunido.Versao, visao: null, cancellationToken).ConfigureAwait(false);
        ConfiguracaoVigente? daChamada = titulos.Count == 0 ? null : await aReenviar.VersaoDaChamadaAsync(reunido.Resultado, cancellationToken).ConfigureAwait(false);
        RegrasDeComprovacaoDaVersao? regras = daChamada is null ? null : ExigenciasDoRecurso.RegrasDe(daChamada.Configuracao.Exigencias);

        return documento => documento.OcorrenciaId is not { } ocorrencia ? candidata : DaOcorrencia(
            regras is not null && ExigenciaDaInscricao.Localizar(regras, documento.ExigenciaId)?.GrupoRepetido is { } grupo
                ? titulos.GetValueOrDefault((grupo, ocorrencia)) : null, candidata);
    }

    private static PessoaDoDocumentoNoRecursoDto? DaOcorrencia(string? titulo, PessoaDoDocumentoNoRecursoDto? candidata) => titulo switch
    {
        null => null,
        TitulosDasOcorrencias.DoCandidato => candidata,
        _ => new(titulo, NomeCivil: null, NomeSocial: null),
    };

    private async Task<PessoaDoDocumentoNoRecursoDto?> CandidataAsync(RecursoReunido reunido, CancellationToken cancellationToken)
    {
        RecursoApresentado recurso = reunido.Recurso;
        ComprovanteInscricao inscricao = await comprovantes
            .ObterPorIdAsync(recurso.InscricaoId, recurso.ComprovanteInscricaoId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"O recurso {recurso.Id} aponta um comprovante que a inscrição não tem.");
        if (PreferenciaDoNome.NomeDeExibicao(inscricao.Respostas) is not { } nome) { return null; }

        (string? civil, string? social) = reunido.Resultado.ChamadaId is null ? (null, null) : IdentificacaoNoCadastro.Nomes(inscricao.Respostas);
        return new(nome, civil, social);
    }
}
