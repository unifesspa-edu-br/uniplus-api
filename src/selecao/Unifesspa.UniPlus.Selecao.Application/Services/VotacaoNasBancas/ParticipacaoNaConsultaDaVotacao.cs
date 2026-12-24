namespace Unifesspa.UniPlus.Selecao.Application.Services.VotacaoNasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

/// <summary>
/// O voto de quem consulta e o que ela pode fazer. Quem não tem a permissão do ato não o pode praticar, e não recebe os
/// impedimentos dele.
/// </summary>
internal static class ParticipacaoNaConsultaDaVotacao
{
    internal static MinhaParticipacaoDto De(VotacaoConsultada consultada)
    {
        ParticipacaoNaAvaliacao participacao = consultada.Votacoes.ParticipacaoDe(consultada.Atuacao, consultada.RecusasDaSituacao);
        bool conduz = consultada.Avaliacao.Leitor.Conduz;
        return new()
        {
            MeuVoto = participacao.MeuVoto is { } voto ? Meu(voto) : null,
            PodeVotar = consultada.Avalia && participacao.PodeVotar,
            ImpedimentosDoVoto = Impedimentos(consultada.Avalia, participacao.ImpedimentosDoVoto),
            Conduz = conduz,
            PodeEncerrar = conduz && participacao.PodeEncerrar,
            ImpedimentosDoEncerramento = Impedimentos(conduz, participacao.ImpedimentosDoEncerramento),
            PodeRegistrarParecer = conduz && participacao.PodeRegistrarParecer,
            ImpedimentosDoParecer = Impedimentos(conduz, participacao.ImpedimentosDoParecer),
        };
    }

    private static MeuVotoDto Meu(VotoDaAvaliacao voto)
    {
        VotoEmClaro emClaro = voto.LerEmClaro();
        return new(
            CodigoComRotulo<SentidoDoMotivo>.De(emClaro.Conteudo.Sentido),
            [.. emClaro.Marcacoes.Marcacoes.Select(static marcacao => new MarcacaoDoParecerDto(marcacao.Chave, marcacao.Resposta.Codigo()))],
            emClaro.Conteudo.Observacao);
    }

    private static ImpedimentoDoAtoDto[] Impedimentos(bool podePraticar, IReadOnlyList<FieldError> recusas) => podePraticar
        ? [.. recusas.Select(static recusa => new ImpedimentoDoAtoDto(recusa.Error.Code, recusa.Error.Message))]
        : [];
}
