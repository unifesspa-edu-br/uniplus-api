namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ValueObjects;

using Inscricoes;

using Kernel.Results;

/// <summary>O preenchimento do formulário de uma convocação, que recebe os arquivos dos documentos dele.</summary>
internal sealed class PreenchimentoDaConvocacaoQueRecebeArquivo(
    FormularioDeUmaConvocacao pedido, DomainError? foraDoPrazo, IPreenchimentoDaConvocacaoRepository preenchimentos)
    : IPreenchimentoQueRecebeArquivo
{
    public Inscricao Inscricao => pedido.Inscricao;

    public FormularioProcesso Formulario => pedido.Pedido.Formulario;

    // O formulário da convocação ainda não tem envio, e por isso não há correção de formulário enviado a receber.
    public CorrecoesDaInscricao Correcoes { get; } = new(pedido.Inscricao.Id, new Dictionary<string, Guid>(StringComparer.Ordinal), []);

    public async Task<IPermissaoParaAlterarArquivos> PermissaoAsync(CancellationToken cancellationToken) =>
        new PermissaoParaAlterarArquivosDaConvocacao(
            Formulario, foraDoPrazo, await PessoasGuardadasAsync(cancellationToken).ConfigureAwait(false));

    public Task<Guid> ObterOuCriarAsync(DocumentoExigido exigencia, ConfiguracaoAvaliavel configuracao, CancellationToken cancellationToken) =>
        preenchimentos.ObterOuCriarAsync(Inscricao.Id, pedido.Convocacao.ParaOPreenchimento(), Formulario.Codigo.Valor, cancellationToken);

    // Há um só documento por exigência e pessoa na inscrição: o que nasceu em outra convocação passa a este preenchimento.
    public async Task ReceberNoDocumentoExistenteAsync(ApresentacaoDeDocumento documento, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(documento);
        Guid proprio = await preenchimentos.ObterOuCriarAsync(
            Inscricao.Id, pedido.Convocacao.ParaOPreenchimento(), Formulario.Codigo.Valor, cancellationToken).ConfigureAwait(false);
        documento.PassarAoPreenchimento(proprio);
    }

    // As pessoas que a avaliação do formulário considera: as da inscrição, as dos formulários anteriores e as do rascunho deste.
    private async Task<IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>> PessoasGuardadasAsync(
        CancellationToken cancellationToken)
    {
        RespostasDosFormulariosAnteriores anteriores = await RespostasDosFormulariosAnteriores
            .LerAsync(pedido, preenchimentos, cancellationToken).ConfigureAwait(false);
        PreenchimentoDoCandidato proprio = await preenchimentos.ObterConteudoAsync(
            Inscricao.Id, [Formulario.Codigo.Valor], pedido.Convocacao.Convocacao.Id, cancellationToken).ConfigureAwait(false);
        return new[] { Inscricao.Formulario.Preenchimento.Grupos, anteriores.Guardado.Grupos, proprio.Grupos }
            .SelectMany(static grupos => grupos)
            .GroupBy(static g => g.Key, StringComparer.Ordinal)
            .ToDictionary(static g => g.Key, static g => g.Last().Value, StringComparer.Ordinal);
    }
}
