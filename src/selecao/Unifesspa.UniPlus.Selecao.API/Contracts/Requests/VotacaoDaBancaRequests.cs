namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using System.ComponentModel;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.Commands.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

/// <summary>O voto sobre o cadastro, que é sigiloso. Enquanto a votação está aberta, um novo envio muda o voto.</summary>
/// <param name="NumeroDaVotacao">A votação em que a pessoa vota, pelo número que a consulta da votação devolve.</param>
/// <param name="Sentido">Se o voto é favorável ou desfavorável à pessoa avaliada.</param>
/// <param name="Marcacoes">A resposta a cada item da lista de conferência da banca.</param>
/// <param name="Observacao">A observação do voto, obrigatória, com até 2.000 caracteres. É guardada cifrada.</param>
public sealed record RegistrarVotoRequest(
    [property: ObrigatorioNoContrato] int? NumeroDaVotacao,
    [property: ObrigatorioNoContrato, AceitaCodigosDe<SentidoDoMotivo>] string? Sentido,
    [property: ObrigatorioNoContrato, Description("Obrigatório; envie [] quando a banca não tem lista de conferência.")]
    IReadOnlyList<MarcacaoDaConferenciaRequest>? Marcacoes,
    [property: ObrigatorioNoContrato] string? Observacao)
{
    // O voto é dado protegido: a impressão padrão do registro o levaria aos logs.
    public override string ToString() => nameof(RegistrarVotoRequest);

    // A lista ausente e o elemento nulo seguem vazios, para que o domínio os recuse junto das demais causas.
    internal VotoDoPedido ParaVoto() => new(Sentido, Observacao,
        [.. (Marcacoes ?? []).Select(static marcacao => new MarcacaoInformada(marcacao?.Chave, marcacao?.Resposta))]);
}

/// <summary>O pedido de contar os votos e encerrar a votação.</summary>
/// <param name="NumeroDaVotacao">A votação a encerrar, pelo número que a consulta da votação devolve.</param>
public sealed record EncerrarVotacaoRequest([property: ObrigatorioNoContrato] int? NumeroDaVotacao);

/// <summary>
/// O parecer sobre a votação que decidiu o cadastro. O resultado não é informado: é o sentido que a votação apurou.
/// </summary>
/// <param name="NumeroDaVotacao">A votação que decidiu o cadastro.</param>
/// <param name="MotivoId">O motivo da decisão, entre os do edital, no mesmo sentido do resultado.</param>
/// <param name="Fundamentacao">
/// O texto que a pessoa avaliada recebe como fundamento, de até 2.000 caracteres. É guardado cifrado.
/// </param>
/// <param name="ItensDoEdital">
/// Os itens do edital citados, só no resultado desfavorável: cada um com 1 a 20 caracteres, numa só linha, sem repetir.
/// </param>
public sealed record RegistrarParecerDaVotacaoRequest(
    [property: ObrigatorioNoContrato] int? NumeroDaVotacao,
    [property: ObrigatorioNoContrato] Guid? MotivoId,
    [property: ObrigatorioNoContrato] string? Fundamentacao,
    IReadOnlyList<string>? ItensDoEdital = null)
{
    public override string ToString() => nameof(RegistrarParecerDaVotacaoRequest);

    internal ParecerFinalInformado ParaParecer() => new(MotivoId, Fundamentacao, ItensDoEdital);
}
