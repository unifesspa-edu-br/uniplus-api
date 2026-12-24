namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Formularios;
using Domain.ValueObjects;

using Inscricoes;

using Kernel.Results;

using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>O preenchimento do formulário de uma convocação, que recebe os arquivos dos documentos dele.</summary>
internal sealed class PreenchimentoDaConvocacaoQueRecebeArquivo(
    FormularioDeUmaConvocacao pedido, DomainError? foraDoPrazo, EnviosJaFeitos enviados,
    IPreenchimentoDaConvocacaoRepository preenchimentos)
    : IPreenchimentoQueRecebeArquivo
{
    private PreenchimentoDoCandidato? _guardado;

    public Inscricao Inscricao => pedido.Inscricao;

    public FormularioProcesso Formulario => pedido.Pedido.Formulario;

    public CorrecoesDaInscricao Correcoes => enviados.Correcoes;

    public IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao> Situacoes => enviados.Situacoes;

    public bool EnviadoEmOutraConvocacao => RecusaDoEnvioEmOutraConvocacao() is not null;

    /// <summary>Lê o que a inscrição já enviou e confere o prazo do formulário no instante dado.</summary>
    public static async Task<PreenchimentoDaConvocacaoQueRecebeArquivo> LerAsync(FormularioDeUmaConvocacao pedido, EnvioDasRespostas envio,
        IPreenchimentoDaConvocacaoRepository preenchimentos, ICorrecaoPendenteRepository correcoes, CancellationToken cancellationToken)
    {
        DomainError? foraDoPrazo = PrazosDeEnvioDosFormularios.RecusaDoEnvio(pedido.Pedido.Prazo, envio.Instante, envio.Fuso);
        EnviosJaFeitos enviados = await EnviosJaFeitos.LerAsync(pedido, preenchimentos, correcoes, cancellationToken).ConfigureAwait(false);
        return new(pedido, foraDoPrazo, enviados, preenchimentos);
    }

    /// <summary>As recusas que não dependem do arquivo pedido: o prazo e o envio em outra convocação saem juntos.</summary>
    public IReadOnlyList<FieldError> RecusasDoMomento() =>
    [
        .. new[] { foraDoPrazo, RecusaDoEnvioEmOutraConvocacao() }.OfType<DomainError>().Select(static erro => new FieldError(null, erro)),
    ];

    public async Task<IPermissaoParaAlterarArquivos> PermissaoAsync(CancellationToken cancellationToken) =>
        new PermissaoParaAlterarArquivosDaConvocacao(Formulario, foraDoPrazo, RecusaDoEnvioEmOutraConvocacao(),
            await PessoasGuardadasAsync(cancellationToken).ConfigureAwait(false), GruposQueRecebemPessoaNova());

    public async Task<FormularioDaInscricao> BaseDaCorrecaoAsync(CancellationToken cancellationToken) =>
        PreenchimentoDaConvocacao.Abrir(Inscricao, pedido.Convocacao.ParaOPreenchimento(), Formulario.Codigo.Valor,
            await GuardadoAsync(cancellationToken).ConfigureAwait(false), Situacoes, Admitidas()).Conteudo;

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

    private DomainError? RecusaDoEnvioEmOutraConvocacao() => ArquivoEnviadoEmOutraConvocacao.RecusaDaAlteracao(
        pedido.Convocacao.Convocacao.Id, Formulario.Codigo.Valor, Situacoes);

    // Depois do envio, a pessoa que entra no grupo só é gravada no envio seguinte, e já pode receber arquivo.
    private HashSet<string> GruposQueRecebemPessoaNova() =>
        Correcoes.RecebeCorrecao(Formulario.Codigo.Valor) ? [.. Admitidas().SubitensPorGrupo.Keys] : [];

    private RespostasAdmitidas Admitidas() =>
        ContextoDaVersaoFixadaResolver.Admitidas(pedido.Convocacao.Versao.Lida.Configuracao, [Formulario]);

    private async Task<PreenchimentoDoCandidato> GuardadoAsync(CancellationToken cancellationToken) =>
        _guardado ??= await preenchimentos.ObterConteudoAsync(
            Inscricao.Id, [Formulario.Codigo.Valor], pedido.Convocacao.Convocacao.Id, cancellationToken).ConfigureAwait(false);

    // As pessoas que a avaliação do formulário considera: as da inscrição, as dos formulários anteriores e as guardadas neste.
    private async Task<IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>> PessoasGuardadasAsync(
        CancellationToken cancellationToken)
    {
        RespostasDosFormulariosAnteriores anteriores = await RespostasDosFormulariosAnteriores
            .LerAsync(pedido, preenchimentos, cancellationToken).ConfigureAwait(false);
        PreenchimentoDoCandidato proprio = await GuardadoAsync(cancellationToken).ConfigureAwait(false);
        return new[] { Inscricao.Formulario.Preenchimento.Grupos, anteriores.Guardado.Grupos, proprio.Grupos }
            .SelectMany(static grupos => grupos)
            .GroupBy(static g => g.Key, StringComparer.Ordinal)
            .ToDictionary(static g => g.Key, static g => g.Last().Value, StringComparer.Ordinal);
    }
}
