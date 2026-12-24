namespace Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os resultados preliminares de cada chamada, um por produto que a versão fixada por ela declara, com o ciclo e a situação. Só usa o que
/// já foi lido do banco.
/// </summary>
internal sealed class ResultadosPreliminaresDaChamada(VersoesDoProcessoLidas versoes, CiclosDosItensDoEdital ciclos, DateTimeOffset agora)
{
    /// <param name="faseIdNaVigente">A fase como a versão vigente a identifica, que é a que as rotas do resultado recebem.</param>
    public Result<IReadOnlyList<ResultadoPreliminarDaChamadaDto>> De(ChamadaPublicadaView chamada, Guid faseIdNaVigente)
    {
        Result<EnvelopeReidratado> lida = versoes.Ler(versoes.Fixada(chamada.VersaoConfiguracaoId));
        if (lida.IsFailure)
        {
            return Falha(lida.Error!);
        }

        IReadOnlyList<PreliminarConsolidado> itens = PreliminaresConsolidados.DaFaseDaChamada(lida.Value!.Configuracao, chamada.FaseChave);

        // Sem resultado consolidado não há prazo a calcular: o cálculo pode ler versões posteriores do edital.
        return itens.Count == 0
            ? Result<IReadOnlyList<ResultadoPreliminarDaChamadaDto>>.Success([])
            : DosItens(chamada, faseIdNaVigente, itens);
    }

    private Result<IReadOnlyList<ResultadoPreliminarDaChamadaDto>> DosItens(
        ChamadaPublicadaView chamada, Guid faseIdNaVigente, IReadOnlyList<PreliminarConsolidado> itens)
    {
        Result<FormulariosDaChamada> envio = FormulariosDaConvocacao.DaChamada(PedidoDaChamada.De(chamada), versoes);
        if (envio.IsFailure)
        {
            return Falha(envio.Error!);
        }

        ConfiguracaoPublicada fixada = envio.Value!.Versao.Lida.Configuracao;
        Dictionary<Guid, IdentidadeDoItemDoEdital> identidades = IdentidadeDoItemDoEdital.Dos(fixada.Cronograma.CronogramaFases, fixada.Avaliacao.Etapas);

        return Result<IReadOnlyList<ResultadoPreliminarDaChamadaDto>>.Success([.. itens.Select(item => Resultado(chamada, faseIdNaVigente, item,
            envio.Value!, ciclos.CicloVigenteDe(new OcorrenciaDaPublicacao(identidades[item.ItemId].Chave, chamada.ChamadaId, BancaId: null))))]);
    }

    private ResultadoPreliminarDaChamadaDto Resultado(
        ChamadaPublicadaView chamada, Guid faseIdNaVigente, PreliminarConsolidado item, FormulariosDaChamada envio, CicloVigenteDoItem ciclo)
    {
        EnvelopeReidratado fixada = envio.Versao.Lida;
        FaseCronograma fase = fixada.Configuracao.Cronograma.CronogramaFases.Single(daVersao => daVersao.Id == item.FaseId);

        return new(faseIdNaVigente, fase.TipoFaseNome, chamada.ChamadaId, chamada.Numero, ciclo.Numero,
            new ProdutoDoResultadoPreliminarDto(item.ItemId, fixada.DadosDeCatalogo.TiposDeAtoCongelados![item.AtoCodigo].Nome),
            CodigoComRotulo<SituacaoDoResultadoPreliminar>.De(Situacao(ciclo, envio.FimDoEnvio())));
    }

    // No último instante do prazo ainda se envia, como na conferência do envio.
    private SituacaoDoResultadoPreliminar Situacao(CicloVigenteDoItem ciclo, DateTimeOffset fimDoEnvio)
    {
        if (ciclo.EstaPublicado)
        {
            return SituacaoDoResultadoPreliminar.Publicado;
        }

        return agora <= fimDoEnvio ? SituacaoDoResultadoPreliminar.EmEnvio : SituacaoDoResultadoPreliminar.EmAvaliacao;
    }

    private static Result<IReadOnlyList<ResultadoPreliminarDaChamadaDto>> Falha(DomainError erro) =>
        Result<IReadOnlyList<ResultadoPreliminarDaChamadaDto>>.Failure(erro);
}
