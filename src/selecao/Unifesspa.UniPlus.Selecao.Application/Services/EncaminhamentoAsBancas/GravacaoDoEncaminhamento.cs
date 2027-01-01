namespace Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class GravacaoDoEncaminhamento(IEncaminhamentosDaConvocacaoRepository encaminhamentos)
{
    internal AvaliacaoDaConvocacao Adicionar(
        ConvocacaoView convocacao, AnaliseDevida analise, Guid banca, DateTimeOffset instante, string? indicadaPor = null)
    {
        ChamadaDosConvocados chamada = new(convocacao.ChamadaId, NumeroDaChamada.Criar(convocacao.NumeroDaChamada).Value!,
            convocacao.ProcessoSeletivoId, convocacao.VersaoConfiguracaoId);
        EncaminhamentoDaConvocacao encaminhamento = EncaminhamentoDaConvocacao.Criar(chamada,
            new(convocacao.Id, convocacao.InscricaoId, convocacao.GrupoDeVagasDeOrigem.ModalidadeCodigo), banca, analise.PrimeiraBancaId, instante, indicadaPor);
        AvaliacaoDaConvocacao avaliacao = AvaliacaoDaConvocacao.Do(encaminhamento);
        encaminhamentos.Adicionar(encaminhamento, avaliacao);
        return avaliacao;
    }
}
