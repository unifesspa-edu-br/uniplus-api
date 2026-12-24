namespace Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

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

        return envio.IsFailure
            ? Falha(envio.Error!)
            : Result<IReadOnlyList<ResultadoPreliminarDaChamadaDto>>.Success([.. itens.Select(item =>
                Resultado(chamada, faseIdNaVigente, new ItemDoResultado(envio.Value!.Versao.Lida, item), envio.Value!))]);
    }

    private ResultadoPreliminarDaChamadaDto Resultado(
        ChamadaPublicadaView chamada, Guid faseIdNaVigente, ItemDoResultado item, FormulariosDaChamada envio)
    {
        CicloVigenteDoItem ciclo = item.Ciclo(ciclos, chamada.ChamadaId);

        return new(faseIdNaVigente, item.Fase.TipoFaseNome, chamada.ChamadaId, chamada.Numero, ciclo.Numero, item.Produto,
            CodigoComRotulo<SituacaoDoResultadoPreliminar>.De(Situacao(ciclo, envio)));
    }

    private SituacaoDoResultadoPreliminar Situacao(CicloVigenteDoItem ciclo, FormulariosDaChamada envio)
    {
        if (ciclo.EstaPublicado)
        {
            return SituacaoDoResultadoPreliminar.Publicado;
        }

        return envio.EnvioAberto(agora) ? SituacaoDoResultadoPreliminar.EmEnvio : SituacaoDoResultadoPreliminar.EmAvaliacao;
    }

    private static Result<IReadOnlyList<ResultadoPreliminarDaChamadaDto>> Falha(DomainError erro) =>
        Result<IReadOnlyList<ResultadoPreliminarDaChamadaDto>>.Failure(erro);
}
