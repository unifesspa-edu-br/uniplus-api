namespace Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Monta as linhas do resultado de uma chamada.</summary>
public sealed class LinhasDaListaDaChamada(
    IInscricaoRepository inscricoes, ParticipacaoDosConvocados participacao, LeituraDosPareceresDosConvocados leitura)
{
    internal async Task<Result<IReadOnlyList<LinhaDaListaDaChamada>>> MontarAsync(
        ChamadaLocalizada chamada, CancellationToken cancellationToken)
    {
        Result<IReadOnlyDictionary<Guid, SituacaoDoConvocado>> pessoas = await participacao
            .ApurarAsync(chamada, chamada.InscricoesConvocadas, cancellationToken).ConfigureAwait(false);
        if (pessoas.IsFailure) return Falha(pessoas.Error!);
        Guid[] ids = [.. chamada.InscricoesConvocadas];
        IReadOnlyList<ResumoDaInscricaoDoProcesso> resumos = await inscricoes.ObterResumosAsync(
            chamada.Origem.ProcessoId, ids, new(Nome: false, Cpf: false), cancellationToken).ConfigureAwait(false);
        IReadOnlyList<MotivoNaLista> motivo = await leitura.MotivosDaFaltaDeEnvioAsync(chamada, cancellationToken).ConfigureAwait(false);
        return Montar(chamada, pessoas.Value!, resumos, motivo);
    }

    private static Result<IReadOnlyList<LinhaDaListaDaChamada>> Montar(ChamadaLocalizada chamada,
        IReadOnlyDictionary<Guid, SituacaoDoConvocado> pessoas, IReadOnlyList<ResumoDaInscricaoDoProcesso> resumos, IReadOnlyList<MotivoNaLista> motivo)
    {
        bool semEnvio = pessoas.Values.Any(static pessoa => pessoa.Participacao == ParticipacaoNoResultadoPreliminar.SemEnvio);
        LinhaDaListaDaChamada[] linhas = Cursos(chamada, Tipos(chamada, semEnvio), pessoas, Numeros(resumos), motivo);
        return linhas.Length == pessoas.Count
            ? Result<IReadOnlyList<LinhaDaListaDaChamada>>.Success(linhas)
            : throw new InvalidOperationException("As convocações não correspondem aos cursos da versão da chamada.");
    }

    internal static TipoDeBanca[] Tipos(ChamadaLocalizada chamada, bool semEnvio)
    {
        TipoDeBanca[] tipos = [.. chamada.Item.LugaresDoResultado()
            .SelectMany(static lugar => lugar.Analises).Select(static analise => analise.Tipo.Codigo).Distinct()];
        if (semEnvio && !tipos.Contains(TipoDeBanca.AnaliseDocumental)) tipos = [.. tipos, TipoDeBanca.AnaliseDocumental];
        return [.. tipos.Order()];
    }

    private static Dictionary<Guid, string> Numeros(IReadOnlyList<ResumoDaInscricaoDoProcesso> resumos) =>
        resumos.ToDictionary(static resumo => resumo.Id, static resumo => resumo.NumeroInscricao
            ?? throw new InvalidOperationException("Uma inscrição da chamada não tem número."));

    private static LinhaDaListaDaChamada[] Cursos(ChamadaLocalizada chamada, TipoDeBanca[] tipos,
        IReadOnlyDictionary<Guid, SituacaoDoConvocado> pessoas, Dictionary<Guid, string> numeros, IReadOnlyList<MotivoNaLista> motivo) =>
        [.. chamada.Versao.Lida.Configuracao.Vagas.DistribuicaoVagas.SelectMany(curso => chamada.Convocados
            .Where(convocado => convocado.GrupoDeVagasDeOrigem.OfertaCursoId == curso.OfertaCursoOrigemId && pessoas.ContainsKey(convocado.InscricaoId))
            .DistinctBy(static convocado => convocado.InscricaoId)
            .Select(convocado => new LinhaDaListaDaChamada(numeros[convocado.InscricaoId], convocado.InscricaoId, curso.OfertaCursoOrigemId,
                curso.OfertaCurso ?? throw new InvalidOperationException("O curso da chamada não está identificado na versão."),
                Analises(pessoas[convocado.InscricaoId], tipos, motivo)))
            .OrderBy(static linha => linha.NumeroDaInscricao, StringComparer.Ordinal))];

    private static AnaliseNaLista[] Analises(SituacaoDoConvocado pessoa, TipoDeBanca[] tipos, IReadOnlyList<MotivoNaLista> motivo) =>
        [.. tipos.Select(tipo => Analise(pessoa, tipo, motivo))];

    internal static AnaliseNaLista Analise(SituacaoDoConvocado pessoa, TipoDeBanca tipo, IReadOnlyList<MotivoNaLista> motivo)
    {
        if (pessoa.Participacao == ParticipacaoNoResultadoPreliminar.SemEnvio)
            return tipo == TipoDeBanca.AnaliseDocumental
                ? new(tipo, SituacaoDaAnaliseNaLista.Indeferida, motivo)
                : new(tipo, SituacaoDaAnaliseNaLista.SemAvaliacao, []);
        AnaliseDaPessoaDto[] feitas = [.. pessoa.Analises.Where(analise => analise.Assunto.Codigo == tipo.Codigo())];
        if (feitas.Length == 0) return new(tipo, SituacaoDaAnaliseNaLista.SemAvaliacao, []);
        if (feitas.Any(static analise => analise.Situacao.Codigo == SituacaoDaAnaliseDaPessoa.Pendente.Codigo()))
            throw new InvalidOperationException("Uma análise do resultado ainda não tem situação.");
        return Decidida(tipo, feitas);
    }

    private static AnaliseNaLista Decidida(TipoDeBanca tipo, AnaliseDaPessoaDto[] feitas)
    {
        AnaliseDaPessoaDto[] indeferidas = [.. feitas.Where(static analise => analise.Situacao.Codigo == SituacaoDaAnaliseDaPessoa.Indeferida.Codigo())];
        return indeferidas.Length == 0
            ? new(tipo, SituacaoDaAnaliseNaLista.Deferida, [])
            : new(tipo, SituacaoDaAnaliseNaLista.Indeferida, Motivos(indeferidas));
    }

    private static MotivoNaLista[] Motivos(AnaliseDaPessoaDto[] indeferidas) =>
        [.. indeferidas.SelectMany(static analise => analise.Motivos).Select(static item => new MotivoNaLista(item.Descricao, item.ItensDoEdital))];

    private static Result<IReadOnlyList<LinhaDaListaDaChamada>> Falha(DomainError erro) =>
        Result<IReadOnlyList<LinhaDaListaDaChamada>>.Failure(erro);
}
