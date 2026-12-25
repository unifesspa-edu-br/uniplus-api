namespace Unifesspa.UniPlus.Selecao.Application.Services;

using System.Collections.Frozen;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Uma inscrição enviada com o que escolhe a configuração em que ela é avaliada: a versão que ela fixou e as opções de curso.</summary>
internal sealed record InscricaoNaVersaoFixada(Guid Id, Guid VersaoFormularioId, Guid? OfertaCursoId, Guid? OfertaCursoSegundaOpcaoId, DateTimeOffset? EnviadaEm)
{
    internal static InscricaoNaVersaoFixada De(ResumoDaInscricaoDoProcesso inscricao) =>
        new(inscricao.Id, inscricao.VersaoFormularioId, inscricao.OfertaCursoId, inscricao.OfertaCursoSegundaOpcaoId, inscricao.EnviadaEm);
}

/// <param name="NumeroDaVersaoQueRege">A versão cujas regras citam os dados: nenhuma data de referência posterior a ela vale.</param>
/// <param name="Citacoes">
/// Os dados que as regras citam, da pessoa candidata e de cada membro, sobre o formulário da versão que a inscrição fixou.
/// </param>
internal sealed record PedidoDeDadosDasInscricoes(
    Guid ProcessoSeletivoId, int NumeroDaVersaoQueRege,
    Func<DefinicaoFormulario, DependenciasDaInscricao.CitacoesDosGatilhos> Citacoes, IReadOnlyList<InscricaoNaVersaoFixada> Inscricoes)
{
    /// <summary>O pedido de quem só cita dados da pessoa candidata, os mesmos em qualquer versão.</summary>
    internal PedidoDeDadosDasInscricoes(Guid processoSeletivoId, int numeroDaVersaoQueRege,
        IReadOnlyCollection<string> dadosCitados, IReadOnlyList<InscricaoNaVersaoFixada> inscricoes)
        : this(processoSeletivoId, numeroDaVersaoQueRege, _ => new(dadosCitados, [], []), inscricoes)
    {
    }

    /// <summary>As respostas lidas como foram gravadas, sem avaliar o formulário, na mesma leitura das de que os dados citados dependem.</summary>
    internal IReadOnlySet<string> RespostasDiretas { get; init; } = FrozenSet<string>.Empty;

    /// <summary>Os dados que não vêm das inscrições e valem para todas as do pedido.</summary>
    internal IReadOnlyDictionary<string, DadoResolvido> Informados { get; init; } = FrozenDictionary<string, DadoResolvido>.Empty;
}

/// <summary>
/// Resolve, em memória, os dados que as regras de uma versão citam sobre as inscrições enviadas. Lê a versão que as inscrições
/// fixaram uma vez só, resolve o contexto uma vez para as inscrições cujos cursos têm as mesmas modalidades e lê as respostas das
/// inscrições da versão juntas, em partes, só as de que os dados dependem. Não grava: o dado calculado que a inscrição ainda não
/// tem volta para quem efetiva o ato gravá-lo (ADR-0181).
/// </summary>
public sealed class ResolucaoDosDadosDasInscricoes(
    ContextoDaVersaoFixadaResolver contextos, ILeitorDasRespostasDasInscricoes leitor,
    DatasDeReferenciaDasVersoesDivulgadas versoes, IResolvedorFusoInstitucional fuso)
{
    internal const int InscricoesPorLeitura = 1000;

    /// <returns>Por inscrição, os dados resolvidos, ou a recusa do contexto da versão dela, que não impede as demais.</returns>
    internal async Task<Result<Dictionary<Guid, Result<DadosResolvidosDaInscricao>>>> ResolverAsync(PedidoDeDadosDasInscricoes pedido, CancellationToken cancellationToken)
    {
        Result<TimeZoneInfo> zona = fuso.Resolver();
        if (zona.IsFailure) return Result<Dictionary<Guid, Result<DadosResolvidosDaInscricao>>>.Failure(zona.Error!);
        ResolucaoEmCurso emCurso = new(pedido, zona.Value!, versoes);
        foreach (IGrouping<Guid, InscricaoNaVersaoFixada> daVersao in pedido.Inscricoes.GroupBy(static inscricao => inscricao.VersaoFormularioId))
        {
            await ResolverVersaoAsync(emCurso, daVersao, cancellationToken).ConfigureAwait(false);
        }
        return Result<Dictionary<Guid, Result<DadosResolvidosDaInscricao>>>.Success(emCurso.Resolvidos);
    }

    private async Task ResolverVersaoAsync(ResolucaoEmCurso emCurso, IGrouping<Guid, InscricaoNaVersaoFixada> daVersao, CancellationToken cancellationToken)
    {
        Result<EnvelopeReidratado> versao = await contextos.LerVersaoAsync(daVersao.Key, emCurso.Pedido.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (versao.IsFailure)
        {
            emCurso.Recusar(daVersao, versao.Error!);
            return;
        }
        List<InscricaoALer> aLer = [];
        foreach (InscricaoNaVersaoFixada[] comAsMesmas in PelasModalidadesDosCursos(versao.Value!.Configuracao, daVersao))
        {
            Result<CitadosComDatas> citados = await CitadosAsync(emCurso, versao.Value!, comAsMesmas[0], cancellationToken).ConfigureAwait(false);
            if (citados.IsFailure) emCurso.Recusar(comAsMesmas, citados.Error!);
            else aLer.AddRange(comAsMesmas.Select(inscricao => new InscricaoALer(inscricao, citados.Value!)));
        }
        await LerEResolverAsync(emCurso, aLer, cancellationToken).ConfigureAwait(false);
    }

    private static IEnumerable<InscricaoNaVersaoFixada[]> PelasModalidadesDosCursos(ConfiguracaoPublicada configuracao, IEnumerable<InscricaoNaVersaoFixada> daVersao)
    {
        OfertasComAsMesmasModalidades ofertas = new(configuracao);
        return daVersao.GroupBy(ofertas.ModalidadesDe).Select(static grupo => grupo.ToArray());
    }

    private static async Task<Result<CitadosComDatas>> CitadosAsync(
        ResolucaoEmCurso emCurso, EnvelopeReidratado versao, InscricaoNaVersaoFixada inscricao, CancellationToken cancellationToken)
    {
        Result<ContextoDaVersaoFixada> contexto = ContextoDaVersaoFixadaResolver.ParaAsOpcoes(
            versao, inscricao.OfertaCursoId, inscricao.OfertaCursoSegundaOpcaoId, FormulariosDaInscricaoNaVersao.De(versao.Configuracao));
        if (contexto.IsFailure) return Result<CitadosComDatas>.Failure(contexto.Error!);
        DadosCitadosNaVersaoFixada citados = new(contexto.Value!, emCurso.Pedido.Citacoes(contexto.Value!.Configuracao.Definicao));
        if (!citados.CalculaDadoDeData) return Result<CitadosComDatas>.Success(new(citados, []));
        Result<IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado>> datas = await emCurso.DatasAsync(inscricao.VersaoFormularioId, cancellationToken).ConfigureAwait(false);
        return datas.IsFailure ? Result<CitadosComDatas>.Failure(datas.Error!) : Result<CitadosComDatas>.Success(new(citados, datas.Value!));
    }

    // As opções de curso mudam a oferta da avaliação, e não as perguntas: a leitura pede a união e cada avaliação usa o que lhe cabe.
    private async Task LerEResolverAsync(ResolucaoEmCurso emCurso, List<InscricaoALer> inscricoes, CancellationToken cancellationToken)
    {
        RespostasPedidas pedidas = RespostasPedidas.Unir(inscricoes.Select(static inscricao => inscricao.Citados).Distinct().Select(static citados => citados.Dados.Pedidas)
            .Append(new(emCurso.Pedido.RespostasDiretas, FrozenDictionary<string, IReadOnlySet<string>>.Empty)));
        foreach (InscricaoALer[] parte in inscricoes.Chunk(InscricoesPorLeitura))
        {
            IReadOnlyList<RespostasLidas> lidas = await leitor.LerAsync([.. parte.Select(static inscricao => inscricao.Inscricao.Id)], pedidas, cancellationToken).ConfigureAwait(false);
            Dictionary<Guid, RespostasLidas> porId = lidas.ToDictionary(static lida => lida.InscricaoId);
            foreach (InscricaoALer inscricao in parte) emCurso.Resolver(inscricao, Lida(porId, inscricao.Inscricao.Id));
        }
    }

    private static RespostasLidas Lida(Dictionary<Guid, RespostasLidas> porId, Guid id) =>
        porId.TryGetValue(id, out RespostasLidas? lida) ? lida
            : throw new InvalidOperationException($"As respostas da inscrição enviada {id} não foram lidas.");

    /// <summary>Os dados citados avaliados na versão para os cursos com as mesmas modalidades, com as datas de referência que valem para ela.</summary>
    private sealed class CitadosComDatas(DadosCitadosNaVersaoFixada dados, IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado> datas)
    {
        internal DadosCitadosNaVersaoFixada Dados => dados;
        internal IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado> Datas => datas;
    }

    private sealed record InscricaoALer(InscricaoNaVersaoFixada Inscricao, CitadosComDatas Citados);

    /// <summary>O pedido, o que já se resolveu dele, o fuso do envio e as datas das versões divulgadas, lidas uma vez só se preciso.</summary>
    private sealed class ResolucaoEmCurso(PedidoDeDadosDasInscricoes pedido, TimeZoneInfo fuso, DatasDeReferenciaDasVersoesDivulgadas versoes)
    {
        private DatasIntroduzidasPelasVersoes? _datas;

        internal PedidoDeDadosDasInscricoes Pedido => pedido;
        internal Dictionary<Guid, Result<DadosResolvidosDaInscricao>> Resolvidos { get; } = [];

        internal void Recusar(IEnumerable<InscricaoNaVersaoFixada> inscricoes, DomainError erro)
        {
            foreach (InscricaoNaVersaoFixada inscricao in inscricoes) Resolvidos[inscricao.Id] = Result<DadosResolvidosDaInscricao>.Failure(erro);
        }

        internal void Resolver(InscricaoALer inscricao, RespostasLidas lida)
        {
            EnvioDasRespostas? envio = inscricao.Inscricao.EnviadaEm is { } instante ? new(instante, fuso) : null;
            DadosResolvidosDaInscricao resolvidos = inscricao.Citados.Dados.Resolver(lida, envio, inscricao.Citados.Datas, pedido.Informados);
            Resolvidos[inscricao.Inscricao.Id] = Result<DadosResolvidosDaInscricao>.Success(resolvidos with
            {
                // São muitas inscrições juntas: o formulário inteiro de cada uma não se retém.
                FormularioAvaliado = null,
                RespostasDiretas = lida.Formulario.Preenchimento.Respostas.Where(resposta => pedido.RespostasDiretas.Contains(resposta.Key))
                    .ToDictionary(static resposta => resposta.Key, static resposta => resposta.Value, StringComparer.Ordinal),
            });
        }

        internal async Task<Result<IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado>>> DatasAsync(Guid versaoFixadaId, CancellationToken cancellationToken)
        {
            _datas ??= await versoes.LerAsync(pedido.ProcessoSeletivoId, pedido.NumeroDaVersaoQueRege, cancellationToken).ConfigureAwait(false);
            return _datas.ParaAInscricaoFixadaEm(versaoFixadaId);
        }
    }
}
