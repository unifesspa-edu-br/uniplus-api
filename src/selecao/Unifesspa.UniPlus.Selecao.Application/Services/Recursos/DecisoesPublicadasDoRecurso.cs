namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Resultados;
using Unifesspa.UniPlus.Selecao.Application.Services.Resultados;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Consulta e apresenta as decisões publicadas para quem recorreu.</summary>
public sealed class DecisoesPublicadasDoRecurso(
    IJulgamentosDoDefinitivoRepository julgamentos, ConfiguracaoVigenteDoProcesso versoes,
    IMotivoDeDecisaoDoProcessoRepository motivos, ICifradorDeTextoSensivel cifrador)
{
    internal async Task<IReadOnlyList<DecisaoPublicadaDto>> ListarAsync(RecursoApresentado recurso, CancellationToken cancellationToken)
    {
        Guid[] elegiveis = [.. recurso.Decisoes.Select(static decisao => decisao.Id)];
        if (elegiveis.Length == 0) { return []; }

        IReadOnlyList<DecisaoPublicadaDoRecurso> publicadas = await julgamentos
            .ListarDecisoesPublicadasAsync(recurso.Id, elegiveis, cancellationToken).ConfigureAwait(false);
        List<DecisaoPublicadaDto> resultado = [];
        foreach (DecisaoPublicadaDoRecurso decisao in publicadas)
        {
            resultado.Add(await ProjetarAsync(recurso.ProcessoSeletivoId, decisao, cancellationToken).ConfigureAwait(false));
        }

        return resultado;
    }

    private async Task<DecisaoPublicadaDto> ProjetarAsync(Guid processoId, DecisaoPublicadaDoRecurso decisao, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> lida = await versoes.LerDaVersaoAsync(processoId, decisao.VersaoRegenteId, cancellationToken).ConfigureAwait(false);
        ConfiguracaoVigente regente = lida.Value ?? throw new InvalidOperationException("A versão que rege o julgamento não pôde ser lida.");
        BancaNaVersaoPublicada banca = BancaNaVersaoPublicada.Achar(regente, decisao.BancaId);
        ResponsavelPeloResultadoDto responsavel = ResponsavelPeloResultado.DaBanca(banca, regente.VersaoConfiguracaoId);
        IReadOnlyList<MotivoDeDecisaoDoProcesso> escolhas = await motivos
            .ListarDaVersaoPublicadaAsync(processoId, regente.NumeroDaVersao, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("Os motivos da versão que rege o julgamento não foram encontrados.");
        MotivoDeDecisaoDoProcesso motivo = escolhas.Single(item => item.MotivoDeDecisaoOrigemId == decisao.MotivoId
            && item.Tipo == decisao.DecisaoRecorrida.TipoDeDecisao && item.Lugar == decisao.DecisaoRecorrida.Lugar);
        string justificativa = (await cifrador.DecifrarAsync(decisao.Justificativa, cancellationToken).ConfigureAwait(false)).ParaTexto();
        return new(ProjecaoDoRecurso.Decisao(decisao.DecisaoRecorrida), CodigoComRotulo<ResultadoDoRecurso>.De(Resultado(decisao.Sentido)),
            new(motivo.Codigo.Valor, motivo.Descricao, decisao.ItensDoEdital), justificativa,
            responsavel.Banca ?? throw new InvalidOperationException("A banca do julgamento não foi encontrada."),
            responsavel.Unidade.Nome, decisao.PublicadaEm);
    }

    private static ResultadoDoRecurso Resultado(SentidoDoMotivo sentido) => sentido switch
    {
        SentidoDoMotivo.Favoravel => ResultadoDoRecurso.Deferido,
        SentidoDoMotivo.Desfavoravel => ResultadoDoRecurso.Indeferido,
        _ => throw new InvalidOperationException("O resultado da decisão é inválido."),
    };
}
