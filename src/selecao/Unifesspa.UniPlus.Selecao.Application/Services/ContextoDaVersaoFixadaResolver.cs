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
/// admite como resposta, a configuração inteira que a avaliação da inscrição lê (ADR-0143) e o ato que
/// publicou a versão, de que é o endereço dos modelos de documento no acervo. Reusado por Salvar, por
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
    Guid AtoCriadorId,
    ConfiguracaoAvaliavel ConfiguracaoDaPrimeiraOpcao,
    ConfiguracaoAvaliavel? ConfiguracaoDaSegundaOpcao,
    IReadOnlyList<OfertaDeCursoCertameDto> OfertasDeCurso)
{
    internal Dictionary<string, DateOnly> ReferenciasPorDado() =>
        DatasDeReferenciaDosDados.ToDictionary(static d => d.Dado, static d => d.Data, StringComparer.Ordinal);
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
        Result<VersaoConfiguracao> resolvida = await VersaoFixadaDaInscricaoResolver
            .ResolverAsync(versaoFormularioId, processoSeletivoId, processoSeletivoRepository, cancellationToken)
            .ConfigureAwait(false);
        if (resolvida.IsFailure)
        {
            return Result<ContextoDaVersaoFixada>.Failure(resolvida.Error!);
        }

        Result<EnvelopeReidratado> reidratado = Reidratar(resolvida.Value!, registroCodecs);
        return reidratado.IsFailure
            ? Result<ContextoDaVersaoFixada>.Failure(reidratado.Error!)
            : DoEnvelope(resolvida.Value!, reidratado.Value!, ofertaCursoId, ofertaCursoSegundaOpcaoId);
    }

    private static Result<ContextoDaVersaoFixada> DoEnvelope(
        VersaoConfiguracao versao, EnvelopeReidratado envelope, Guid? ofertaCursoId, Guid? ofertaCursoSegundaOpcaoId)
    {
        RespostasAdmitidas admitidas = Admitidas(envelope.Configuracao);
        Guid? primeira = ofertaCursoId is { } escolhida && admitidas.OfertasDeCurso.Contains(escolhida) ? escolhida : null;
        Guid? segunda = OpcoesDeCursoDaInscricao.SegundaAdmissivel(primeira, ofertaCursoSegundaOpcaoId, admitidas) ? ofertaCursoSegundaOpcaoId : null;
        Result<ConfiguracaoDaOpcao> daPrimeira = ConfiguracaoDasOfertas(envelope, primeira is { } id ? [id] : []);
        if (daPrimeira.IsFailure)
        {
            return Result<ContextoDaVersaoFixada>.Failure(daPrimeira.Error!);
        }
        return segunda is { } segundaId
            ? DaSegundaOpcao(versao, envelope, admitidas, daPrimeira.Value!, primeira!.Value, segundaId)
            : ComReferenciaDosDados(versao, envelope, admitidas, daPrimeira.Value!, daPrimeira.Value!.Configuracao, null);
    }

    private static Result<ContextoDaVersaoFixada> DaSegundaOpcao(
        VersaoConfiguracao versao, EnvelopeReidratado envelope, RespostasAdmitidas admitidas,
        ConfiguracaoDaOpcao daPrimeira, Guid primeira, Guid segunda)
    {
        Result<ConfiguracaoDaOpcao> uniao = ConfiguracaoDasOfertas(envelope, [primeira, segunda]);
        Result<ConfiguracaoDaOpcao> soASegunda = ConfiguracaoDasOfertas(envelope, [segunda]);
        return uniao.IsFailure || soASegunda.IsFailure
            ? Result<ContextoDaVersaoFixada>.Failure((uniao.IsFailure ? uniao : soASegunda).Error!)
            : ComReferenciaDosDados(versao, envelope, admitidas, uniao.Value!, daPrimeira.Configuracao, soASegunda.Value!.Configuracao);
    }

    private static Result<ContextoDaVersaoFixada> ComReferenciaDosDados(
        VersaoConfiguracao versao, EnvelopeReidratado envelope, RespostasAdmitidas admitidas,
        ConfiguracaoDaOpcao dasEscolhidas, ConfiguracaoAvaliavel daPrimeira, ConfiguracaoAvaliavel? daSegunda)
    {
        admitidas = admitidas with
        {
            Definicoes = admitidas.Definicoes.ToDictionary(static d => d.Key,
                d => dasEscolhidas.Avaliavel.Ofertas.TryGetValue(d.Key, out IReadOnlySet<string>? oferta)
                    ? d.Value with { OpcoesPermitidas = oferta } : d.Value, StringComparer.Ordinal),
        };
        return Result<ContextoDaVersaoFixada>.Success(new ContextoDaVersaoFixada(
            envelope.Configuracao.DatasDeReferenciaDosDados, dasEscolhidas.Avaliavel.Ofertas, admitidas, dasEscolhidas.Configuracao,
            versao.AtoCriadorId, daPrimeira, daSegunda, OfertasDaVersao(envelope.Configuracao)));
    }

    /// <summary>O envelope congelado da versão, lido pelo codec que sabe ler a versão de esquema dele.</summary>
    public static Result<EnvelopeReidratado> Reidratar(VersaoConfiguracao versao, IRegistroCodecsEnvelope registroCodecs)
    {
        ArgumentNullException.ThrowIfNull(versao);
        ArgumentNullException.ThrowIfNull(registroCodecs);

        return registroCodecs.LeAVersao(versao.SchemaVersion)
            ? registroCodecs.Reidratar(versao)
            : Result<EnvelopeReidratado>.Failure(new DomainError(
                ErrosCodecEnvelope.VersaoDesconhecida,
                $"A versão '{versao.SchemaVersion}' do envelope congelado não está entre as capacidades de leitura reconhecidas pelo codec vivo."));
    }

    private sealed record ConfiguracaoDaOpcao(DefinicaoAvaliavel Avaliavel, ConfiguracaoAvaliavel Configuracao);

    private static Result<ConfiguracaoDaOpcao> ConfiguracaoDasOfertas(EnvelopeReidratado envelope, IReadOnlyCollection<Guid> ofertasDeCurso)
    {
        Result<DefinicaoAvaliavel> avaliavel = DefinicaoAvaliavelDoProcesso.DoCongelado(envelope, ofertasDeCurso);
        return avaliavel.IsFailure
            ? Result<ConfiguracaoDaOpcao>.Failure(avaliavel.Error!)
            : Result<ConfiguracaoDaOpcao>.Success(new ConfiguracaoDaOpcao(
                avaliavel.Value!, ConfiguracaoAvaliavelDoProcesso.DoCongelado(envelope.Configuracao, avaliavel.Value!, ofertasDeCurso)));
    }

    /// <summary>
    /// As ofertas de curso de cada versão pedida — a da inscrição, nunca a vigente. Cada processo tem
    /// as versões lidas uma vez e cada versão é reidratada uma vez. Versão que não se lê não derruba o
    /// resultado: fica de fora.
    /// </summary>
    public async Task<Dictionary<Guid, IReadOnlyList<OfertaDeCursoCertameDto>>> OfertasDasVersoesAsync(IEnumerable<(Guid ProcessoSeletivoId, Guid VersaoFormularioId)> versoesPedidas,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(versoesPedidas);
        ArgumentNullException.ThrowIfNull(processoSeletivoRepository);
        ArgumentNullException.ThrowIfNull(registroCodecs);

        Dictionary<Guid, IReadOnlyList<OfertaDeCursoCertameDto>> ofertas = [];
        foreach (IGrouping<Guid, (Guid ProcessoSeletivoId, Guid VersaoFormularioId)> doProcesso in versoesPedidas.Distinct().GroupBy(static v => v.ProcessoSeletivoId))
        {
            IReadOnlyList<VersaoConfiguracao> versoes = await processoSeletivoRepository
                .ObterVersoesAsync(doProcesso.Key, cancellationToken)
                .ConfigureAwait(false);
            AcrescentarOfertas(doProcesso.Select(static v => v.VersaoFormularioId), versoes, ofertas);
        }

        return ofertas;
    }

    private void AcrescentarOfertas(
        IEnumerable<Guid> pedidas, IReadOnlyList<VersaoConfiguracao> versoes, Dictionary<Guid, IReadOnlyList<OfertaDeCursoCertameDto>> ofertas)
    {
        foreach (Guid versaoId in pedidas)
        {
            VersaoConfiguracao? versao = versoes.FirstOrDefault(v => v.Id == versaoId);
            if (versao is null)
            {
                continue;
            }
            Result<EnvelopeReidratado> reidratado = Reidratar(versao, registroCodecs);
            if (reidratado.IsSuccess)
            {
                ofertas[versaoId] = OfertasDaVersao(reidratado.Value!.Configuracao);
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
                .Select(static d => new OfertaDeCursoCertameDto(
                    d.OfertaCursoOrigemId, d.OfertaCurso!.CursoNome, d.OfertaCurso.CursoGrau, d.OfertaCurso.UnidadeOfertanteNome, d.OfertaCurso.CidadeDoLocalDeOferta, d.OfertaCurso.RegimeDeTurno, d.OfertaCurso.Turnos)),
        ];
    }

    public static RespostasAdmitidas Admitidas(ConfiguracaoPublicada configuracaoPublicada)
    {
        ArgumentNullException.ThrowIfNull(configuracaoPublicada);

        IReadOnlyList<FormularioProcesso> formularios = FormulariosDaInscricaoNaVersao.De(configuracaoPublicada);
        return new RespostasAdmitidas(
            DefinicoesDasRespostasDaInscricao(configuracaoPublicada, formularios),
            DadosDeNivelSuperiorDaInscricao(configuracaoPublicada, formularios),
            SubitensDosGruposDaInscricao(configuracaoPublicada, formularios),
            configuracaoPublicada.Vagas.DistribuicaoVagas.Select(static d => d.OfertaCursoOrigemId).ToHashSet(),
            TermosDaInscricao(configuracaoPublicada, formularios),
            FormulariosDasRespostasDaVersao.Montar(configuracaoPublicada, formularios))
        { OpcoesDeCurso = configuracaoPublicada.Vagas.OpcoesDeCurso };
    }

    private static Dictionary<TermoNoFormulario, TermoAdmitido> TermosDaInscricao(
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

    private static Dictionary<string, DefinicaoDaResposta> DefinicoesDasRespostasDaInscricao(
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

    private static HashSet<string> DadosDeNivelSuperiorDaInscricao(
        ConfiguracaoPublicada configuracaoPublicada, IReadOnlyList<FormularioProcesso> formularios) =>
        configuracaoPublicada.Coleta.Itens
            .Where(f => formularios.Any(formulario => formulario.Id == f.FormularioId))
            .Select(static f => f.DadoCodigo)
            .ToHashSet(StringComparer.Ordinal);

    private static Dictionary<string, IReadOnlySet<string>> SubitensDosGruposDaInscricao(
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
