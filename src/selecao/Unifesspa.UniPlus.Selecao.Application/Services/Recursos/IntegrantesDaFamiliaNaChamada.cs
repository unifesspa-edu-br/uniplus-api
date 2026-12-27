namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Services.Resultados;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Como os comprovantes da própria pessoa chamam cada integrante da família: o título é o mesmo que ela já viu.</summary>
public sealed class IntegrantesDaFamiliaNaChamada(
    IConvocacaoReader convocacoes, ILeitorDosEnviosDasInscricoes envios, IComprovanteDaInscricaoRepository comprovantes)
{
    internal static string? TituloDoDocumento(
        DocumentoRecusadoDaPessoa recusado, IReadOnlyDictionary<(string Grupo, string OcorrenciaId), string> titulos) =>
        recusado.GrupoCodigo is { } grupo && recusado.Documento.OcorrenciaId is { } ocorrencia
            ? titulos.GetValueOrDefault((grupo, ocorrencia)) : null;

    /// <summary>Os títulos das pessoas a que os documentos respondem; sem documento de pessoa da família, nada se lê.</summary>
    internal async Task<IReadOnlyDictionary<(string Grupo, string OcorrenciaId), string>> TitulosDosAsync(
        ResultadoRecorrivel resultado, Guid inscricaoId, DocumentosRecusados recusados, VisaoDoComprovante visao, CancellationToken cancellationToken) =>
        recusados.Documentos.Any(static recusado => recusado.Documento.OcorrenciaId is not null)
            ? await TitulosAsync(inscricaoId, resultado.ChamadaId!.Value, recusados.VersaoDaChamada!, visao, cancellationToken).ConfigureAwait(false)
            : new Dictionary<(string Grupo, string OcorrenciaId), string>();

    /// <param name="inscricaoId">A inscrição da própria pessoa.</param>
    /// <param name="chamadaId">A chamada do resultado contestado.</param>
    /// <param name="versao">A versão do edital que a chamada segue, onde estão os grupos da família.</param>
    /// <param name="visao">Quem vai ler os títulos.</param>
    /// <param name="cancellationToken">O cancelamento da leitura.</param>
    /// <param name="ate">O instante limite dos comprovantes; nulo para considerar todos.</param>
    /// <returns>O título de cada pessoa, pelo grupo e ocorrência; o da convocação vale sobre o da inscrição.</returns>
    internal async Task<IReadOnlyDictionary<(string Grupo, string OcorrenciaId), string>> TitulosAsync(
        Guid inscricaoId, Guid chamadaId, ConfiguracaoVigente versao, VisaoDoComprovante visao, CancellationToken cancellationToken, DateTimeOffset? ate = null)
    {
        IReadOnlyList<GrupoDoProcesso> grupos = DadosDaVersao.DosFormularios(versao.Lida, [.. versao.Configuracao.Coleta.Formularios]).Grupos;
        Dictionary<(string Grupo, string OcorrenciaId), string> titulos = [];
        foreach (Guid comprovanteId in await ComprovantesAsync(inscricaoId, chamadaId, ate, cancellationToken).ConfigureAwait(false))
        {
            ComprovanteInscricao comprovante = await comprovantes
                .ObterPorIdAsync(inscricaoId, comprovanteId, cancellationToken).ConfigureAwait(false)
                ?? throw new InvalidOperationException($"O comprovante {comprovanteId} consta dos envios e não está guardado.");
            AcrescentarTitulos(titulos, grupos, comprovante, visao);
        }

        return titulos;
    }

    private static void AcrescentarTitulos(
        Dictionary<(string Grupo, string OcorrenciaId), string> titulos, IReadOnlyList<GrupoDoProcesso> grupos,
        ComprovanteInscricao comprovante, VisaoDoComprovante visao)
    {
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> gruposDoComprovante =
            visao == VisaoDoComprovante.Titular ? comprovante.GruposComNumerosDeDocumento() : comprovante.Grupos;
        FormaDoIdentificador forma = visao == VisaoDoComprovante.Titular ? FormaDoIdentificador.Completo : FormaDoIdentificador.Mascarado;
        foreach (((string Grupo, string OcorrenciaId) chave, string titulo) in
            TitulosDasOcorrencias.Dos(grupos, gruposDoComprovante, forma))
        {
            titulos.TryAdd(chave, titulo);
        }
    }

    private async Task<IReadOnlyList<Guid>> ComprovantesAsync(Guid inscricaoId, Guid chamadaId, DateTimeOffset? ate, CancellationToken cancellationToken)
    {
        IReadOnlyList<ConvocacaoView> daInscricao = await convocacoes.DaInscricaoAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        Guid convocacaoId = daInscricao.Single(convocacao => convocacao.ChamadaId == chamadaId).Id;
        EnviosDasInscricoes feitos = await envios.ListarAsync([inscricaoId], cancellationToken).ConfigureAwait(false);

        return [.. feitos.Comprovantes
            .Where(comprovante => comprovante.ConvocacaoId == convocacaoId || comprovante.ConvocacaoId is null)
            .Where(comprovante => ate is null || comprovante.Instante <= ate.Value)
            .OrderBy(static comprovante => comprovante.ConvocacaoId is null).ThenByDescending(static comprovante => comprovante.Instante)
            .Select(static comprovante => comprovante.Id)];
    }
}
