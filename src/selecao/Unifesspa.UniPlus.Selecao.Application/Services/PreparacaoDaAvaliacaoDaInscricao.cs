namespace Unifesspa.UniPlus.Selecao.Application.Services;

using System.Text.Json;

using Abstractions;

using Domain.Entities;
using Domain.Services;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// Prepara e faz a avaliação da inscrição fora do envio — no rascunho, na leitura e na consulta do
/// candidato (ADR-0143): mescla o que chegou ao que a inscrição já gravou, apura os derivados do
/// sistema de que a avaliação depende e a entrega à <see cref="AvaliacaoDaInscricao"/>. Nenhuma etapa é
/// dada como concluída, porque o candidato ainda preenche; e o derivado que não se consegue apurar
/// fica indeterminado, sem recusar — quem recusa é o envio.
/// </summary>
public sealed class PreparacaoDaAvaliacaoDaInscricao(IConferenciaEnderecoGeo conferenciaEnderecoGeo)
{
    /// <param name="respostasRecebidas">As respostas que chegaram; o campo ausente vale o que já está gravado.</param>
    /// <param name="gruposRecebidos">As ocorrências que chegaram, por grupo; o grupo ausente vale o que já está gravado.</param>
    /// <param name="envio">O instante em que as respostas seriam gravadas, de que se contam os limites de data relativos a ele.</param>
    public async Task<Result<ResultadoDaAvaliacaoDaInscricao>> AvaliarAsync(
        Inscricao inscricao,
        ContextoDaVersaoFixada contexto,
        IReadOnlyDictionary<string, JsonElement> respostasRecebidas,
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaRespondida>> gruposRecebidos,
        EnvioDasRespostas envio,
        ArquivosDaInscricao arquivos,
        CancellationToken cancellationToken,
        PreenchimentoDoCandidato? preenchimentoOriginal = null)
    {
        ArgumentNullException.ThrowIfNull(inscricao);
        ArgumentNullException.ThrowIfNull(contexto);
        ArgumentNullException.ThrowIfNull(respostasRecebidas);
        ArgumentNullException.ThrowIfNull(gruposRecebidos);
        ArgumentNullException.ThrowIfNull(conferenciaEnderecoGeo);
        ArgumentNullException.ThrowIfNull(arquivos);
        ArgumentNullException.ThrowIfNull(envio);

        IReadOnlyDictionary<string, JsonElement> respostas = inscricao.Formulario.Preenchimento.RespostasAposMesclar(respostasRecebidas);
        Dictionary<string, IReadOnlyList<OcorrenciaRespondida>> grupos = MesclarGrupos(inscricao, gruposRecebidos, preenchimentoOriginal ?? inscricao.Formulario.Preenchimento);
        Dictionary<string, DadoResolvido> derivados = await ApurarDerivadosAsync(inscricao, contexto, respostasRecebidas, respostas, envio.Dia, cancellationToken).ConfigureAwait(false);

        return AvaliarMesclado(contexto, respostas, grupos, derivados, envio, arquivos);
    }

    private static Result<ResultadoDaAvaliacaoDaInscricao> AvaliarMesclado(
        ContextoDaVersaoFixada contexto, IReadOnlyDictionary<string, JsonElement> respostas,
        Dictionary<string, IReadOnlyList<OcorrenciaRespondida>> grupos, Dictionary<string, DadoResolvido> derivados,
        EnvioDasRespostas envio, ArquivosDaInscricao arquivos)
    {
        return AvaliacaoDaInscricaoPorOpcao.Avaliar(
            contexto,
            EntradaDaAvaliacaoDaInscricao.Montar(
                DerivadosDoSistemaInscricao.ComOsDerivados(contexto.Admitidas.Definicoes), new EntradaDaAvaliacaoDaInscricao(
                respostas, grupos, derivados, new HashSet<string>(StringComparer.Ordinal), envio,
                arquivos.ApresentacoesVerificadas(),
                NaFaseDaInscricao: true)));
    }

    private async Task<Dictionary<string, DadoResolvido>> ApurarDerivadosAsync(
        Inscricao inscricao, ContextoDaVersaoFixada contexto,
        IReadOnlyDictionary<string, JsonElement> respostasRecebidas, IReadOnlyDictionary<string, JsonElement> respostas,
        DateOnly dia, CancellationToken cancellationToken)
    {
        HashSet<string> citados = new(AvaliacaoDaInscricao.DerivadosDoSistemaCitados(contexto.Configuracao), StringComparer.Ordinal);
        if (DerivadosDoSistemaInscricao.IdadeCitada(contexto.Configuracao)) citados.Add(DerivadosDoSistemaInscricao.IdadeNaDataDoEnvio);
        bool residenciaDoEnvio = !inscricao.EhRascunho && !TrazEnderecoResidencial(respostasRecebidas)
            && inscricao.Formulario.Derivados.Keys.Any(DerivadosDoSistemaInscricao.DadosDaResidencia.Contains);
        Dictionary<string, DadoResolvido> derivados = new(await DerivadosDoSistemaInscricao.ApurarAsync(
            respostas, contexto.DatasDeReferenciaDosDados, conferenciaEnderecoGeo,
            residenciaDoEnvio ? citados.Except(DerivadosDoSistemaInscricao.DadosDaResidencia).ToHashSet(StringComparer.Ordinal) : citados,
            DiaDaIdade(inscricao, contexto, dia), inscricao.Formulario, cancellationToken).ConfigureAwait(false), StringComparer.Ordinal);
        if (residenciaDoEnvio)
        {
            IncorporarResidenciaGravada(inscricao, citados, derivados);
        }
        return derivados;
    }

    private static DateOnly? DiaDaIdade(Inscricao inscricao, ContextoDaVersaoFixada contexto, DateOnly dia) =>
        contexto.Admitidas.Formularios.FormularioDoDado(DerivadosDoSistemaInscricao.IdadeNaDataDoEnvio) is not null
            ? DerivadosDoSistemaInscricao.DiaDaIdade(inscricao, dia) : null;

    private static void IncorporarResidenciaGravada(Inscricao inscricao, IReadOnlySet<string> citados, Dictionary<string, DadoResolvido> derivados)
    {
        foreach ((string dado, DadoResolvido resolvido) in DerivadosDoSistemaInscricao.ResidenciaGravada(inscricao.Formulario.Derivados, citados))
        {
            derivados[dado] = resolvido;
        }
    }

    private static Dictionary<string, IReadOnlyList<OcorrenciaRespondida>> MesclarGrupos(
        Inscricao inscricao, IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaRespondida>> recebidos, PreenchimentoDoCandidato original)
    {
        Dictionary<string, IReadOnlyList<OcorrenciaRespondida>> grupos = InscricaoRequestMapper.ParaAvaliacao(inscricao.Formulario.Preenchimento.Grupos);
        foreach ((string codigo, IReadOnlyList<OcorrenciaRespondida> ocorrencias) in recebidos)
        {
            grupos[codigo] = ocorrencias;
        }
        return CalculosGravadosDaFamilia.Incorporar(grupos, original);
    }

    private static bool TrazEnderecoResidencial(IReadOnlyDictionary<string, JsonElement> respostasRecebidas) =>
        respostasRecebidas.TryGetValue(DerivadosDoSistemaInscricao.EnderecoResidencial, out JsonElement endereco)
        && endereco.ValueKind != JsonValueKind.Null;
}
