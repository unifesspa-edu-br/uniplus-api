namespace Unifesspa.UniPlus.Selecao.Application.Services;

using System.Text.Json;

using Domain.Entities;
using Domain.Errors;
using Domain.Services;
using Domain.ValueObjects;

using Inscricoes;

using Kernel.Results;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// A conferência das respostas de um formulário enviado, sem depender de quem o envia. As recusas se acumulam em
/// <see cref="RespostasDoEnvio.Recusas"/>, na ordem em que os passos são chamados: receber, conferir os endereços,
/// conferir os valores e os municípios e, por último, concluir.
/// </summary>
public sealed class ConferenciaDasRespostasDoEnvio(
    ConferenciaDoEnderecoDaInscricao enderecos, ConferenciaDosMunicipiosDaInscricao municipios)
{
    /// <summary>Mescla o que chegou com o guardado e recusa o que não depende do Geo nem da avaliação: a forma e o endereço.</summary>
    public static RespostasDoEnvio Receber(PreenchimentoDoCandidato guardado, CorpoDoRascunho recebido, RespostasAdmitidas admitidas)
    {
        ArgumentNullException.ThrowIfNull(guardado);
        ArgumentNullException.ThrowIfNull(recebido);
        CorpoDoRascunho mesclado = new(
            new Dictionary<string, JsonElement>(guardado.RespostasAposMesclar(recebido.Respostas), StringComparer.Ordinal),
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(guardado.GruposAposMesclar(recebido.Grupos), StringComparer.Ordinal),
            recebido.Aceites);
        return new(recebido, mesclado,
        [
            .. PreenchimentoDoCandidato.RecusasDeForma(recebido.Respostas, recebido.Grupos, admitidas).Where(static r => !PreenchimentoDoCandidato.EhRecusaDeValor(r)),
            .. guardado.RecusasDoEnderecoEnviado(recebido.Respostas, admitidas),
        ]);
    }

    /// <summary>Confere no Geo os endereços que ninguém recusou.</summary>
    public async Task<ConferenciaDosEnderecos> ConferirEnderecosAsync(
        RespostasDoEnvio respostas, RespostasAdmitidas admitidas, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(respostas);
        ConferenciaDosEnderecos endereco = await enderecos.ConferirAsync(respostas.Conferiveis, admitidas, aoEnviar: true, cancellationToken).ConfigureAwait(false);
        respostas.Recusas.AddRange(endereco.Recusas);
        return endereco;
    }

    /// <summary>
    /// Recusa os valores, tira as recusas de campos que a avaliação escondeu e confere os municípios dos campos não
    /// recusados. As recusas dos municípios só entram ao concluir.
    /// </summary>
    public async Task<ResultadoDaConferenciaDosMunicipios> ConferirValoresEMunicipiosAsync(
        RespostasDoEnvio respostas, ContextoDaVersaoFixada contexto, AvaliacaoFormulario formulario, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(respostas);
        ArgumentNullException.ThrowIfNull(contexto);
        respostas.Recusas.AddRange(RecusasDosValores(respostas, contexto.Admitidas, formulario));
        ManterAsVisiveis(respostas.Recusas, formulario);
        return await municipios.ConferirAsync(contexto.Configuracao.Definicao, contexto.Admitidas, formulario,
            respostas.Mesclado.Respostas, respostas.Mesclado.Grupos, respostas.CamposRecusados, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Com o Geo fora do ar, o que depende dele não se recusa; com o Geo respondendo, nada depende dele.</summary>
    public static DependenciaDoGeo? DependenciaDoGeoForaDoAr(
        RespostasDoEnvio respostas, ContextoDaVersaoFixada contexto, DerivadosCalculados derivados, ConferenciaDosEnderecos endereco)
    {
        ArgumentNullException.ThrowIfNull(respostas);
        ArgumentNullException.ThrowIfNull(contexto);
        ArgumentNullException.ThrowIfNull(derivados);
        ArgumentNullException.ThrowIfNull(endereco);
        return endereco.GeoIndisponivel is null ? null
            : new DependenciaDoGeo(contexto.Configuracao.Definicao, derivados.Indeterminados, CaminhosRespondidos(respostas.Mesclado));
    }

    /// <summary>
    /// Acrescenta as recusas próprias de quem envia, depois as dos itens obrigatórios e dos termos e, por último, as dos
    /// municípios. A dos obrigatórios e termos considera o que já foi recusado antes dela.
    /// </summary>
    /// <param name="contexto">Com os nomes do login entre as respostas admitidas, que decidem a recusa do nome social.</param>
    public static void Concluir(
        RespostasDoEnvio respostas, IEnumerable<FieldError> proprias, ContextoDaVersaoFixada contexto, AvaliacaoFormulario formulario,
        ResultadoDaConferenciaDosMunicipios municipiosConferidos, DependenciaDoGeo? dependencia, DateOnly dia)
    {
        ArgumentNullException.ThrowIfNull(respostas);
        ArgumentNullException.ThrowIfNull(contexto);
        ArgumentNullException.ThrowIfNull(municipiosConferidos);
        bool nomeSocialRecusado = ConferenciaDosNomesDoTitular.RecusasDoNomeSocialAoEnviar(respostas.Mesclado.Respostas, contexto.Admitidas).Any();
        HashSet<string> camposDoGeo = [.. municipiosConferidos.Recusas.Select(static r => r.Field).OfType<string>()];
        IEnumerable<FieldError> doFormulario = VeredictoDeSubmissao.AvaliarDistinguindoOGeo(
                AvaliacaoDaInscricao.DosFormulariosAvaliados(contexto.Configuracao, formulario), contexto.Admitidas.Termos, respostas.Recebido.Aceites, dia, dependencia)
            .Where(static r => !r.DependeDoGeo).Select(static r => r.Recusa)
            .Where(e => !nomeSocialRecusado || !string.Equals(e.Field, ConjuntoBasicoDaInscricao.NomeSocial, StringComparison.Ordinal))
            .Where(e => e.Field is null || !camposDoGeo.Contains(e.Field))
            .Where(e => ManterRecusa(e, respostas.Recusas));
        respostas.Recusas.AddRange(proprias.Concat(doFormulario).Concat(municipiosConferidos.Recusas));
    }

    internal static bool ManterRecusa(FieldError recusa, IReadOnlyList<FieldError> anteriores) =>
        (recusa.Error.Code != InscricaoErrorCodes.ItemObrigatorioAusente || !OpcaoRecusada(recusa.Field, anteriores))
        && (recusa.Error.Code is not (InscricaoErrorCodes.RespostaInvalida or InscricaoErrorCodes.EnderecoForaDoGmail)
            || !anteriores.Any(r => r.Field == recusa.Field && r.Error.Code == InscricaoErrorCodes.ValorForaDoTipo));

    private static bool OpcaoRecusada(string? campo, IReadOnlyList<FieldError> recusas) => campo is not null && recusas.Any(r =>
        (r.Error.Code == InscricaoErrorCodes.OpcaoNaoPermitida || r.Error.Code == InscricaoErrorCodes.ValorForaDoTipo) && r.Field is { } caminho
        && (string.Equals(caminho, campo, StringComparison.Ordinal) || caminho.StartsWith(campo + "[", StringComparison.Ordinal)));

    private static List<FieldError> RecusasDosValores(RespostasDoEnvio respostas, RespostasAdmitidas admitidas, AvaliacaoFormulario formulario) =>
        PreenchimentoDoCandidato.SemRecusasDeValoresOcultos(
            PreenchimentoDoCandidato.RecusasDeForma(RespostasParaConferencia(respostas, admitidas), GruposParaConferencia(respostas, admitidas), admitidas, envio: true)
                .Where(PreenchimentoDoCandidato.EhRecusaDeValor), formulario);

    private static void ManterAsVisiveis(List<FieldError> recusas, AvaliacaoFormulario formulario)
    {
        List<FieldError> aplicaveis = PreenchimentoDoCandidato.SemRecusasDeValoresOcultos(recusas, formulario);
        recusas.Clear();
        recusas.AddRange(aplicaveis);
    }

    // O município que veio só do guardado está com o nome junto; para conferir o valor, vale o código.
    private static Dictionary<string, JsonElement> RespostasParaConferencia(RespostasDoEnvio respostas, RespostasAdmitidas admitidas) =>
        respostas.Mesclado.Respostas.ToDictionary(static r => r.Key, r =>
            !respostas.Recebido.Respostas.ContainsKey(r.Key)
            && admitidas.Definicoes.TryGetValue(r.Key, out DefinicaoDaResposta? definicao) && definicao.EhMunicipio
                ? ValorDeMunicipio.ComoCodigo(r.Value) : r.Value, StringComparer.Ordinal);

    private static Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> GruposParaConferencia(RespostasDoEnvio respostas, RespostasAdmitidas admitidas) =>
        respostas.Mesclado.Grupos.ToDictionary(static g => g.Key, g => respostas.Recebido.Grupos.ContainsKey(g.Key) ? g.Value
            : (IReadOnlyList<OcorrenciaDeGrupoInscricao>)[.. g.Value.Select(o => o with
            {
                Respostas = o.Respostas.ToDictionary(static r => r.Key, r =>
                    admitidas.Definicoes.TryGetValue(r.Key, out DefinicaoDaResposta? definicao) && definicao.EhMunicipio
                        ? ValorDeMunicipio.ComoCodigo(r.Value) : r.Value, StringComparer.Ordinal),
            })], StringComparer.Ordinal);

    private static HashSet<string> CaminhosRespondidos(CorpoDoRascunho preenchimento) =>
    [
        .. preenchimento.Respostas.Where(static r => !RespostaDeCampo.EstaVazia(r.Value)).Select(static r => r.Key),
        .. preenchimento.Grupos.SelectMany(static g => g.Value.SelectMany(o => o.Respostas
            .Where(static r => !RespostaDeCampo.EstaVazia(r.Value)).Select(r => $"{g.Key}.{o.Id}.{r.Key}"))),
    ];
}
