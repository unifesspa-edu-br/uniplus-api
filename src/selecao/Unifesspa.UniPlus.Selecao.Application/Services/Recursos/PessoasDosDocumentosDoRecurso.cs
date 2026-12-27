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
/// Quem recorreu e a quem cada documento do recurso se refere, para a banca. A própria pessoa candidata vem pelo comprovante da
/// inscrição que o recurso guarda, com nome de exibição e CPF mascarado na análise documental. O integrante da família vem, nos
/// documentos do recurso, com o nome informado só no recurso contra a análise documental e pelo número nos demais; sem CPF.
/// </summary>
public sealed class PessoasDosDocumentosDoRecurso(
    IComprovanteDaInscricaoRepository comprovantes, DocumentosAReenviarDaPessoa aReenviar, IntegrantesDaFamiliaNaChamada integrantes)
{
    /// <summary>A pessoa que apresentou o recurso.</summary>
    internal async Task<PessoaQueRecorreuDto> QuemRecorreuAsync(
        RecursoAbertoPelaBanca aberto, RecursoReunido reunido, CancellationToken cancellationToken)
    {
        ComprovanteInscricao inscricao = await InscricaoAsync(reunido.Recurso, cancellationToken).ConfigureAwait(false);
        string? cpf = ExigenciasDaBanca.MostraCpfEFamiliaNoRecurso(aberto.Julgamento.TipoDeDecisao)
            ? IdentificacaoNoCadastro.DigitosDoCpfDaPessoaCandidata(inscricao.TodasAsRespostas())
            : null;

        return new(PreferenciaDoNome.NomeDeExibicao(inscricao.Respostas), cpf is null ? null : Cpf.Mascarar(cpf));
    }

    /// <summary>Como a banca lê quem é da família: com o nome informado ou, sem visão, só pelo número.</summary>
    internal static VisaoDoComprovante? VisaoDosFamiliares(TipoMotivoDeDecisao tipo) =>
        ExigenciasDaBanca.MostraCpfEFamiliaNoRecurso(tipo) ? VisaoDoComprovante.Titular : null;

    /// <summary>A pessoa de cada documento da versão; sem documento, nada se lê.</summary>
    internal async Task<Func<DocumentoNoRecurso, PessoaDoDocumentoNoRecursoDto?>> LerAsync(
        TipoMotivoDeDecisao tipo, RecursoReunido reunido, CancellationToken cancellationToken)
    {
        if (reunido.Versao.Conteudo.Documentos.Count == 0) { return static _ => null; }

        PessoaDoDocumentoNoRecursoDto? candidata = await CandidataAsync(reunido, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<(string Grupo, string OcorrenciaId), string> titulos = await integrantes.TitulosDaVersaoAsync(
            aReenviar, reunido.Resultado, reunido.Recurso.InscricaoId, reunido.Versao, VisaoDosFamiliares(tipo), cancellationToken).ConfigureAwait(false);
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
        _ => new(titulo),
    };

    private async Task<PessoaDoDocumentoNoRecursoDto?> CandidataAsync(
        RecursoReunido reunido, CancellationToken cancellationToken)
    {
        ComprovanteInscricao inscricao = await InscricaoAsync(reunido.Recurso, cancellationToken).ConfigureAwait(false);
        if (PreferenciaDoNome.NomeDeExibicao(inscricao.Respostas) is not { } nome) { return null; }

        return new(nome);
    }

    private async Task<ComprovanteInscricao> InscricaoAsync(RecursoApresentado recurso, CancellationToken cancellationToken) =>
        await comprovantes.ObterPorIdAsync(recurso.InscricaoId, recurso.ComprovanteInscricaoId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"O recurso {recurso.Id} aponta um comprovante que a inscrição não tem.");
}
