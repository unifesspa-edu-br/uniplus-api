namespace Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O único lugar em que as consultas do resultado preliminar perguntam quem ficou sem concluir o envio. O critério é o da
/// <see cref="ColetaDeclarada.EnvioDaConvocacaoConcluido"/>, na versão que a chamada fixou.
/// </summary>
public sealed class EnvioDosConvocados(ILeitorDosEnviosDasInscricoes leitor)
{
    /// <param name="chamada">A chamada.</param>
    /// <param name="envio">Os formulários dela, com o fim do envio.</param>
    /// <param name="inscricaoIds">As inscrições convocadas de que se quer saber.</param>
    /// <param name="cancellationToken">Cancelamento.</param>
    /// <returns>As inscrições sem envio, ou nulo enquanto alguém ainda pode enviar, quando a pergunta não tem resposta.</returns>
    internal async Task<IReadOnlySet<Guid>?> SemEnvioAsync(
        ChamadaLocalizada chamada, FormulariosDaChamada envio, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken)
    {
        return envio.EnvioAberto(chamada.Origem.Instante)
            ? null
            : await SemConcluirAsync(chamada, envio, inscricaoIds, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>As inscrições que não concluíram o envio até agora, esteja o prazo aberto ou não.</summary>
    internal async Task<IReadOnlySet<Guid>> SemConcluirAsync(
        ChamadaLocalizada chamada, FormulariosDaChamada envio, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken)
    {
        EnviosDasInscricoes envios = await leitor.ListarAsync(inscricaoIds, cancellationToken).ConfigureAwait(false);
        ILookup<Guid, CodigoDoFormulario> porInscricao = envios.Formularios
            .Where(EhDeConvocacao).ToLookup(static enviado => enviado.InscricaoId, static enviado => CodigoDoFormulario.Criar(enviado.FormularioCodigo).Value!);
        ColetaDeclarada coleta = envio.Versao.Lida.Configuracao.Coleta;

        return inscricaoIds.Where(inscricaoId => !coleta.EnvioDaConvocacaoConcluido(chamada.Produto.FaseId, porInscricao[inscricaoId].ToHashSet())).ToHashSet();
    }

    // O formulário sem convocação é o da própria inscrição. O enviado em outra convocação não conclui o envio desta, mas também não prova
    // que a pessoa deixou de enviar: aqui ele conta, e ela sai pendente, nunca sem envio.
    private static bool EhDeConvocacao(FormularioEnviado enviado) => enviado.ConvocacaoId is not null;
}
