namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ValueObjects;

internal sealed class PreenchimentoDaInscricaoQueRecebeArquivo(
    Inscricao inscricao, CorrecoesDaInscricao correcoes, IDocumentoDaInscricaoRepository documentos,
    PermissaoParaAlterarArquivosResolver permissoes, TimeProvider timeProvider) : IPreenchimentoQueRecebeArquivo
{
    public Inscricao Inscricao => inscricao;

    public CorrecoesDaInscricao Correcoes => correcoes;

    public Task<FormularioDaInscricao> BaseDaCorrecaoAsync(CancellationToken cancellationToken) => Task.FromResult(inscricao.Formulario);

    public async Task<IPermissaoParaAlterarArquivos> PermissaoAsync(CancellationToken cancellationToken) =>
        await permissoes.ResolverAsync(inscricao, correcoes, timeProvider.GetUtcNow(), cancellationToken).ConfigureAwait(false);

    public async Task<Guid> ObterOuCriarAsync(DocumentoExigido exigencia, ConfiguracaoAvaliavel configuracao, CancellationToken cancellationToken)
    {
        string codigo = exigencia.FormularioCodigo.Valor;
        Guid? existente = await documentos.ObterPreenchimentoAsync(inscricao.Id, codigo, cancellationToken).ConfigureAwait(false);
        if (existente is { } id)
        {
            return id;
        }
        string fase = configuracao.Fases.Single(f => f.Id == exigencia.ExigidoNaFaseId).Chave.Valor;
        return await documentos.CriarPreenchimentoAsync(
            inscricao.Id, codigo, fase, inscricao.Formulario.VersaoFormularioId, timeProvider.GetUtcNow(), cancellationToken).ConfigureAwait(false);
    }

    // Os documentos da inscrição já estão no preenchimento dela.
    public Task ReceberNoDocumentoExistenteAsync(ApresentacaoDeDocumento documento, CancellationToken cancellationToken) => Task.CompletedTask;
}
