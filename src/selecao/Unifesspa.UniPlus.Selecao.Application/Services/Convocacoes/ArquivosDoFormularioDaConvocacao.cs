namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Domain.Interfaces;
using Domain.ProcessosSeletivos.Formularios;

using Inscricoes;

using Kernel.Results;

using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>
/// Os arquivos que as convocações da inscrição receberam, com o que a pessoa pode fazer com eles a partir do formulário pedido:
/// o prazo é o dele, na versão da chamada.
/// </summary>
public sealed class ArquivosDoFormularioDaConvocacao(
    DocumentosEnviadosDaInscricao enviados, IPreenchimentoDaConvocacaoRepository preenchimentos,
    ICorrecaoPendenteRepository correcoes, RelogioDoEnvio relogio)
{
    internal async Task<Result<ArquivosLidosDaConvocacao>> CarregarAsync(
        FormularioDeUmaConvocacao pedido, CancellationToken cancellationToken)
    {
        Result<EnvioDasRespostas> envio = relogio.Agora();
        return envio.IsFailure
            ? Result<ArquivosLidosDaConvocacao>.ValidationFailure(envio.Errors)
            : Result<ArquivosLidosDaConvocacao>.Success(await CarregarNoInstanteAsync(pedido, envio.Value!, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>A mesma leitura no instante que quem chama já fixou, para o prazo e os arquivos valerem no mesmo momento.</summary>
    internal async Task<ArquivosLidosDaConvocacao> CarregarNoInstanteAsync(
        FormularioDeUmaConvocacao pedido, EnvioDasRespostas envio, CancellationToken cancellationToken)
    {
        DomainError? foraDoPrazo = PrazosDeEnvioDosFormularios.RecusaDoEnvio(pedido.Pedido.Prazo, envio.Instante, envio.Fuso);
        EnviosJaFeitos jaFeitos = await EnviosJaFeitos.LerAsync(pedido, preenchimentos, correcoes, cancellationToken).ConfigureAwait(false);
        PreenchimentoDaConvocacaoQueRecebeArquivo preenchimento = new(pedido, foraDoPrazo, jaFeitos, preenchimentos);
        IPermissaoParaAlterarArquivos permissao = await preenchimento.PermissaoAsync(cancellationToken).ConfigureAwait(false);
        ArquivosDaInscricao arquivos = await enviados.CarregarDaConvocacaoAsync(
            pedido.Inscricao.Id, preenchimento.Correcoes, permissao, cancellationToken).ConfigureAwait(false);
        return new(arquivos, preenchimento, envio.Instante);
    }
}
