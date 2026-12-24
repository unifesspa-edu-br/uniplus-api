namespace Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands;
using Unifesspa.UniPlus.Selecao.Application.DTOs.DecisoesDaHomologacao;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Salva as decisões da banca e, com elas, os dados calculados que as inscrições ainda não tinham (ADR-0181). A falha por inscrição
/// alterada pode deixar gravações na transação: quem chama precisa desfazê-la por inteiro.
/// </summary>
internal sealed class GravacaoDasDecisoes(ICifradorDeTextoSensivel cifrador, IDecisoesDaHomologacaoRepository decisoes,
    IGravacaoDosDadosCalculados calculados, IUserContext usuario, IUnitOfWork unidade)
{
    internal async Task<Result<ReciboDasDecisoesDto>> GravarAsync(PedidoDaDecisao pedido, CondicoesDoAto condicoes,
        InscricoesAptas aptas, AtoAutorizadoDaBanca ato, DateTimeOffset instante, CancellationToken ct)
    {
        IReadOnlyDictionary<Guid, int> revisoesLidas = await calculados.PrepararAsync(aptas.CalculadosAGravar, instante, ct).ConfigureAwait(false);
        TextoSensivel? texto = pedido.TextoParaGravar();
        TextoSensivelCifrado? cifrado = texto is null ? null : await cifrador.CifrarAsync(texto, ct).ConfigureAwait(false);
        AutoriaDoRegistro autoria = new AutoriaDoRegistro(usuario.UserId!, usuario.NomeCompleto, instante);
        DecisaoDaBanca parecer = new DecisaoDaBanca(pedido.Resultado!.Value, pedido.MotivoId, cifrado);
        AdicionarDecisoes(condicoes, aptas, ato, autoria, parecer);
        if (await SalvarEAvancarRevisoesAsync(revisoesLidas, ct).ConfigureAwait(false))
            return Result<ReciboDasDecisoesDto>.Success(new(aptas.Aptas.Count, instante));
        unidade.DescartarAlteracoesNaoSalvas();
        return Result<ReciboDasDecisoesDto>.Failure(Conflito);
    }

    /// <returns>Falso quando uma inscrição mudou depois de lida.</returns>
    private async Task<bool> SalvarEAvancarRevisoesAsync(IReadOnlyDictionary<Guid, int> revisoesLidas, CancellationToken ct)
    {
        try { await unidade.SalvarAlteracoesAsync(ct).ConfigureAwait(false); }
        catch (Exception ex) when (OptimisticConcurrencyViolation.Is(ex)) { return false; }
        return await calculados.TentarAvancarRevisoesAsync(revisoesLidas, ct).ConfigureAwait(false);
    }

    private void AdicionarDecisoes(CondicoesDoAto condicoes, InscricoesAptas aptas, AtoAutorizadoDaBanca ato,
        AutoriaDoRegistro autoria, DecisaoDaBanca parecer)
    {
        IEnumerable<DecisaoDaHomologacaoDaInscricao> registros = aptas.Aptas.Select(inscricao => Registrar(condicoes, aptas, ato, autoria, parecer, inscricao));
        foreach (DecisaoDaHomologacaoDaInscricao registro in registros) decisoes.Adicionar(registro);
    }

    private static DecisaoDaHomologacaoDaInscricao Registrar(CondicoesDoAto condicoes, InscricoesAptas aptas,
        AtoAutorizadoDaBanca ato, AutoriaDoRegistro autoria, DecisaoDaBanca parecer, InscricaoDoPedido inscricao)
    {
        Guid id = inscricao.Resumo.Id;
        Result<DecisaoDaHomologacaoDaInscricao> registro = DecisaoDaHomologacaoDaInscricao.Registrar(condicoes.Homologacao!.Ocorrencia, id,
            ato.VersaoConfiguracaoId, ato.Vinculos.BancaId, parecer, autoria, aptas.Vigentes.GetValueOrDefault(id)?.Id);
        return registro.Value ?? throw new InvalidOperationException("A decisão conferida é inválida.");
    }

    private static readonly DomainError Conflito = new(ConcorrenciaErrorCodes.Conflito, "A inscrição mudou antes de o parecer ser registrado. Repita a operação.");
}
