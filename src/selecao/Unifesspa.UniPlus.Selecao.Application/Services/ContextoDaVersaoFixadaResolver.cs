namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Abstractions;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Dados;
using Domain.ValueObjects;

using DTOs;

using Kernel.Results;


/// <summary>
/// O contexto de avaliação dos formulários da inscrição na versão da inscrição (<see cref="VersaoDaInscricaoResolver"/>) —
/// nunca a vigente por relógio (UNI-REQ-0084): a data de
/// referência dos dados congelada na publicação, a oferta de valores de cada campo, o que a versão
/// admite como resposta e a configuração inteira que a avaliação da inscrição lê (ADR-0143). Reusado por Salvar, por
/// Submeter e pela consulta do candidato, que avaliam a mesma versão do mesmo jeito.
/// </summary>
/// <remarks>
/// <see cref="Configuracao"/> vale para as ofertas que a inscrição escolheu: com a 1ª e a 2ª opção, a
/// união das distribuições das duas, de onde saem o formulário, os valores admitidos e os documentos.
/// As modalidades, porém, são por opção, porque cada oferta tem a distribuição dela:
/// <see cref="ConfiguracaoDaPrimeiraOpcao"/> e <see cref="ConfiguracaoDaSegundaOpcao"/> leem cada uma só a
/// distribuição da oferta da opção. A segunda é nula sem 2ª opção avaliável — não declarada, sem 1ª ou
/// em versão que admite uma só opção. <see cref="OfertasDeCurso"/> são as ofertas da versão fixada, com o
/// que as nomeia, para quem escolhe a opção não depender do certame vivo.
/// </remarks>
public sealed record ContextoDaVersaoFixada(
    IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado> DatasDeReferenciaDosDados,
    IReadOnlyDictionary<string, IReadOnlySet<string>> Ofertas,
    RespostasAdmitidas Admitidas,
    ConfiguracaoAvaliavel Configuracao,
    ConfiguracaoAvaliavel ConfiguracaoDaPrimeiraOpcao,
    ConfiguracaoAvaliavel? ConfiguracaoDaSegundaOpcao,
    IReadOnlyList<OfertaDeCursoCertameDto> OfertasDeCurso,
    IReadOnlyDictionary<Guid, ModeloDaExigencia>? ModelosDasExigencias = null)
{
    internal Dictionary<string, DateOnly> ReferenciasPorDado() =>
        DatasDeReferenciaDosDados.ToDictionary(static d => d.Dado, static d => d.Data, StringComparer.Ordinal);

    // Responde pela versão, e não pelo que está gravado: o grupo sem ninguém também é da inscrição.
    internal bool GrupoEhDaInscricao(string? grupoRepetido) =>
        grupoRepetido is null || Admitidas.SubitensPorGrupo.ContainsKey(grupoRepetido);
}

public sealed class ContextoDaVersaoFixadaResolver(
    IProcessoSeletivoRepository processoSeletivoRepository, IRegistroCodecsEnvelope registroCodecs)
{
    /// <param name="ofertaCursoId">
    /// A oferta de curso da 1ª opção que a inscrição escolhe — a gravada, ou a que o corpo da requisição
    /// grava. Nula, a avaliação lê a união de todas as distribuições (<see cref="ConfiguracaoAvaliavelDoProcesso"/>).
    /// </param>
    /// <param name="ofertaCursoSegundaOpcaoId">
    /// A oferta de curso da 2ª opção. Só conta com a 1ª escolhida e se a versão fixada admite duas
    /// opções: a recusa da 2ª fora disso é do agregado, não da avaliação.
    /// </param>
    /// <remarks>Lê <paramref name="versaoFormularioId"/> como está: o rascunho já tem de ter adotado a divulgada (<see cref="VersaoDaInscricaoResolver.AdotarAsync"/>).</remarks>
    public async Task<Result<ContextoDaVersaoFixada>> ResolverAsync(Guid versaoFormularioId,
        Guid processoSeletivoId,
        Guid? ofertaCursoId,
        Guid? ofertaCursoSegundaOpcaoId,
        CancellationToken cancellationToken)
    {
        Result<EnvelopeReidratado> versao = await LerVersaoAsync(versaoFormularioId, processoSeletivoId, cancellationToken).ConfigureAwait(false);
        return versao.IsFailure
            ? Result<ContextoDaVersaoFixada>.Failure(versao.Error!)
            : ParaAsOpcoes(versao.Value!, ofertaCursoId, ofertaCursoSegundaOpcaoId, FormulariosDaInscricaoNaVersao.De(versao.Value!.Configuracao));
    }

    /// <summary>
    /// A versão congelada, lida uma vez para quem resolve o contexto de várias inscrições dela com
    /// <see cref="ParaAsOpcoes"/>.
    /// </summary>
    internal async Task<Result<EnvelopeReidratado>> LerVersaoAsync(Guid versaoFormularioId, Guid processoSeletivoId, CancellationToken cancellationToken)
    {
        Result<VersaoConfiguracao> resolvida = await VersaoFixadaDaInscricaoResolver
            .ResolverAsync(versaoFormularioId, processoSeletivoId, processoSeletivoRepository, cancellationToken)
            .ConfigureAwait(false);
        return resolvida.IsFailure
            ? Result<EnvelopeReidratado>.Failure(resolvida.Error!)
            : Reidratar(resolvida.Value!, registroCodecs);
    }

    /// <summary>O contexto de uma versão já lida, para os formulários que se vai avaliar.</summary>
    public static Result<ContextoDaVersaoFixada> ParaAsOpcoes(
        EnvelopeReidratado versaoLida, Guid? ofertaCursoId, Guid? ofertaCursoSegundaOpcaoId,
        IReadOnlyList<FormularioProcesso> formularios)
    {
        ArgumentNullException.ThrowIfNull(versaoLida);
        ArgumentNullException.ThrowIfNull(formularios);

        RespostasAdmitidas admitidas = Admitidas(versaoLida.Configuracao, formularios);
        Guid? primeira = ofertaCursoId is { } escolhida && admitidas.OfertasDeCurso.Contains(escolhida) ? escolhida : null;
        Guid? segunda = OpcoesDeCursoDaInscricao.SegundaAdmissivel(primeira, ofertaCursoSegundaOpcaoId, admitidas) ? ofertaCursoSegundaOpcaoId : null;
        Result<ConfiguracaoDaOpcao> daPrimeira = ConfiguracaoDasOfertas(versaoLida, formularios, primeira is { } id ? [id] : []);
        if (daPrimeira.IsFailure)
        {
            return Result<ContextoDaVersaoFixada>.Failure(daPrimeira.Error!);
        }
        return segunda is { } segundaId
            ? DaSegundaOpcao(versaoLida, admitidas, daPrimeira.Value!, [primeira!.Value, segundaId])
            : ComReferenciaDosDados(versaoLida, admitidas, daPrimeira.Value!, daPrimeira.Value!.Configuracao, null);
    }

    private static Result<ContextoDaVersaoFixada> DaSegundaOpcao(
        EnvelopeReidratado versaoLida, RespostasAdmitidas admitidas,
        ConfiguracaoDaOpcao daPrimeira, IReadOnlyList<Guid> opcoes)
    {
        IReadOnlyList<FormularioProcesso> formularios = daPrimeira.Configuracao.FormulariosAvaliados;
        Result<ConfiguracaoDaOpcao> uniao = ConfiguracaoDasOfertas(versaoLida, formularios, opcoes);
        Result<ConfiguracaoDaOpcao> soASegunda = ConfiguracaoDasOfertas(versaoLida, formularios, [opcoes[1]]);
        return uniao.IsFailure || soASegunda.IsFailure
            ? Result<ContextoDaVersaoFixada>.Failure((uniao.IsFailure ? uniao : soASegunda).Error!)
            : ComReferenciaDosDados(versaoLida, admitidas, uniao.Value!, daPrimeira.Configuracao, soASegunda.Value!.Configuracao);
    }

    private static Result<ContextoDaVersaoFixada> ComReferenciaDosDados(
        EnvelopeReidratado versaoLida, RespostasAdmitidas admitidas,
        ConfiguracaoDaOpcao dasEscolhidas, ConfiguracaoAvaliavel daPrimeira, ConfiguracaoAvaliavel? daSegunda)
    {
        admitidas = ComAsOpcoes(admitidas, dasEscolhidas.Avaliavel.Ofertas);
        return Result<ContextoDaVersaoFixada>.Success(new ContextoDaVersaoFixada(
            versaoLida.Configuracao.DatasDeReferenciaDosDados, dasEscolhidas.Avaliavel.Ofertas, admitidas, dasEscolhidas.Configuracao,
            daPrimeira, daSegunda, OfertasDaVersao(versaoLida.Configuracao), versaoLida.DadosDeCatalogo.ModelosDasExigencias));
    }

    /// <summary>O que a versão admite, com as opções que cada campo oferece.</summary>
    internal static RespostasAdmitidas ComAsOpcoes(RespostasAdmitidas admitidas, IReadOnlyDictionary<string, IReadOnlySet<string>> ofertas) =>
        admitidas with
        {
            Definicoes = admitidas.Definicoes.ToDictionary(static d => d.Key,
                d => ofertas.TryGetValue(d.Key, out IReadOnlySet<string>? oferta) ? d.Value with { OpcoesPermitidas = oferta } : d.Value,
                StringComparer.Ordinal),
        };

    /// <summary>O documento congelado da versão, lido pelo codec que sabe ler a versão de esquema dele.</summary>
    public static Result<EnvelopeReidratado> Reidratar(VersaoConfiguracao versao, IRegistroCodecsEnvelope registroCodecs)
    {
        ArgumentNullException.ThrowIfNull(versao);
        ArgumentNullException.ThrowIfNull(registroCodecs);

        return registroCodecs.LeAVersao(versao.SchemaVersion)
            ? registroCodecs.Reidratar(versao)
            : Result<EnvelopeReidratado>.Failure(new DomainError(
                ErrosCodecEnvelope.VersaoDesconhecida,
                $"A versão '{versao.SchemaVersion}' do documento congelado não está entre as capacidades de leitura reconhecidas pelo codec vivo."));
    }

    private sealed record ConfiguracaoDaOpcao(DefinicaoAvaliavel Avaliavel, ConfiguracaoAvaliavel Configuracao);

    private static Result<ConfiguracaoDaOpcao> ConfiguracaoDasOfertas(
        EnvelopeReidratado versaoLida, IReadOnlyList<FormularioProcesso> formularios, IReadOnlyCollection<Guid> ofertasDeCurso)
    {
        Result<DefinicaoAvaliavel> avaliavel = DefinicaoAvaliavelDoProcesso.DoCongelado(versaoLida, ofertasDeCurso);
        return avaliavel.IsFailure
            ? Result<ConfiguracaoDaOpcao>.Failure(avaliavel.Error!)
            : Result<ConfiguracaoDaOpcao>.Success(new ConfiguracaoDaOpcao(
                avaliavel.Value!, ConfiguracaoAvaliavelDoProcesso.DoCongelado(versaoLida.Configuracao, avaliavel.Value!, formularios, ofertasDeCurso)));
    }

    /// <summary>Lê as ofertas da versão da inscrição; uma versão ilegível não impede a lista.</summary>
    public async Task<Dictionary<(Guid ProcessoSeletivoId, Guid VersaoFormularioId), IReadOnlyList<OfertaDeCursoCertameDto>>> OfertasDasVersoesAsync(
        IEnumerable<(Guid ProcessoSeletivoId, Guid VersaoFormularioId)> versoesPedidas, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(versoesPedidas);
        HashSet<(Guid ProcessoSeletivoId, Guid VersaoFormularioId)> pedidas = [.. versoesPedidas];
        Dictionary<(Guid ProcessoSeletivoId, Guid VersaoFormularioId), IReadOnlyList<OfertaDeCursoCertameDto>> ofertas = [];
        if (pedidas.Count == 0)
        {
            return ofertas;
        }
        IReadOnlyList<VersaoConfiguracao> versoes = await processoSeletivoRepository
            .ObterVersoesPorIdsAsync([.. pedidas.Select(static v => v.VersaoFormularioId).Distinct()], cancellationToken).ConfigureAwait(false);
        AcrescentarOfertas(pedidas, versoes, ofertas);
        return ofertas;
    }

    private void AcrescentarOfertas(HashSet<(Guid ProcessoSeletivoId, Guid VersaoFormularioId)> pedidas,
        IReadOnlyList<VersaoConfiguracao> versoes, Dictionary<(Guid ProcessoSeletivoId, Guid VersaoFormularioId), IReadOnlyList<OfertaDeCursoCertameDto>> ofertas)
    {
        foreach (VersaoConfiguracao versao in versoes.Where(v => pedidas.Contains((v.ProcessoSeletivoId, v.Id))))
        {
            Result<EnvelopeReidratado> reidratado = Reidratar(versao, registroCodecs);
            if (reidratado.IsSuccess)
            {
                ofertas[(versao.ProcessoSeletivoId, versao.Id)] = OfertasDaVersao(reidratado.Value!.Configuracao);
            }
        }
    }

    public static List<OfertaDeCursoCertameDto> OfertasDaVersao(ConfiguracaoPublicada configuracaoPublicada)
    {
        ArgumentNullException.ThrowIfNull(configuracaoPublicada);

        return
        [
            .. configuracaoPublicada.Vagas.DistribuicaoVagas
                .Where(static d => d.OfertaCurso is not null)
                .OrderBy(static d => d.OfertaCursoOrigemId.ToString(), StringComparer.Ordinal)
                .Select(static d => OfertaDeCursoCertameDto.DaCopia(d.OfertaCursoOrigemId, d.OfertaCurso!)),
        ];
    }

    /// <summary>O que a versão admite como resposta nos formulários da inscrição.</summary>
    public static RespostasAdmitidas Admitidas(ConfiguracaoPublicada configuracaoPublicada) =>
        Admitidas(configuracaoPublicada, FormulariosDaInscricaoNaVersao.De(configuracaoPublicada));

    /// <summary>O que a versão admite como resposta nos <paramref name="formularios"/> indicados, sejam ou não da inscrição.</summary>
    /// <remarks>
    /// As opções restritas pela oferta de curso não vêm aqui: dependem das ofertas avaliadas, e quem chama as aplica sobre
    /// este resultado, como a leitura do contexto da inscrição faz.
    /// </remarks>
    public static RespostasAdmitidas Admitidas(
        ConfiguracaoPublicada configuracaoPublicada, IReadOnlyList<FormularioProcesso> formularios)
    {
        ArgumentNullException.ThrowIfNull(configuracaoPublicada);
        ArgumentNullException.ThrowIfNull(formularios);

        return new RespostasAdmitidas(
            DefinicoesDasRespostas(configuracaoPublicada, formularios),
            DadosDeNivelSuperior(configuracaoPublicada, formularios),
            SubitensDosGrupos(configuracaoPublicada, formularios),
            configuracaoPublicada.Vagas.DistribuicaoVagas.Select(static d => d.OfertaCursoOrigemId).ToHashSet(),
            TermosDosFormularios(configuracaoPublicada, formularios),
            FormulariosDasRespostasDaVersao.Montar(configuracaoPublicada, formularios))
        { OpcoesDeCurso = configuracaoPublicada.Vagas.OpcoesDeCurso };
    }

    private static Dictionary<TermoNoFormulario, TermoAdmitido> TermosDosFormularios(
        ConfiguracaoPublicada configuracaoPublicada, IReadOnlyList<FormularioProcesso> formularios)
    {
        Dictionary<TermoNoFormulario, TermoAdmitido> termos = [];
        foreach (FormularioProcesso formulario in formularios)
        {
            foreach (TermoExigidoFormulario termo in configuracaoPublicada.Coleta.TermosExigidos.Where(t => t.FormularioId == formulario.Id))
            {
                termos.TryAdd(new TermoNoFormulario(formulario.Codigo.Valor, termo.Codigo), termo.ParaAceite());
            }
        }

        return termos;
    }

    private static Dictionary<string, DefinicaoDaResposta> DefinicoesDasRespostas(
        ConfiguracaoPublicada configuracaoPublicada, IReadOnlyList<FormularioProcesso> formularios)
    {
        Dictionary<string, DefinicaoDaResposta> definicoes = new(StringComparer.Ordinal);
        IEnumerable<DadoColetado> coletados = configuracaoPublicada.Coleta.Campos.Where(f => formularios.Any(formulario => formulario.Id == f.FormularioId));
        Dictionary<string, OpcoesDoDado> opcoes = configuracaoPublicada.Coleta.OpcoesDosDados
            .ToDictionary(static o => o.DadoCodigo, StringComparer.Ordinal);
        foreach (DadoColetado dado in coletados)
        {
            definicoes.TryAdd(dado.DadoCodigo, DefinicaoComLimites(dado, opcoes.GetValueOrDefault(dado.DadoCodigo)));
        }

        return definicoes;
    }

    private static DefinicaoDaResposta DefinicaoComLimites(DadoColetado dado, OpcoesDoDado? opcoes)
    {
        DefinicaoDaResposta definicao = DefinicaoDaResposta.De(dado.TipoDeCampo, dado.ClassificacaoProtecao, dado.Formato, dado.DadoCodigo);
        return definicao with
        {
            PossuiOpcoesDeclaradas = opcoes is not null,
            QuantidadeMinimaDeEscolhas = DefinicaoDaResposta.MinimoEfetivo(dado.DadoCodigo, opcoes?.QuantidadeMinimaDeEscolhas),
            QuantidadeMaximaDeEscolhas = opcoes?.QuantidadeMaximaDeEscolhas,
        };
    }

    private static HashSet<string> DadosDeNivelSuperior(
        ConfiguracaoPublicada configuracaoPublicada, IReadOnlyList<FormularioProcesso> formularios) =>
        configuracaoPublicada.Coleta.Itens
            .Where(f => formularios.Any(formulario => formulario.Id == f.FormularioId))
            .Select(static f => f.DadoCodigo)
            .ToHashSet(StringComparer.Ordinal);

    private static Dictionary<string, IReadOnlySet<string>> SubitensDosGrupos(
        ConfiguracaoPublicada configuracaoPublicada, IReadOnlyList<FormularioProcesso> formularios)
    {
        Dictionary<string, IReadOnlySet<string>> subitens = new(StringComparer.Ordinal);
        foreach (GrupoColetado grupo in configuracaoPublicada.Coleta.GruposColetados.Where(g => formularios.Any(formulario => formulario.Id == g.FormularioId)))
        {
            subitens.TryAdd(grupo.Codigo, grupo.Subitens.Select(static s => s.DadoCodigo).ToHashSet(StringComparer.Ordinal));
        }

        return subitens;
    }
}
