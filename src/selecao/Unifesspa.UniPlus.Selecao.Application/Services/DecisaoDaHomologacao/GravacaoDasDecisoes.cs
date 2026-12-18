namespace Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.DecisoesDaHomologacao;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class GravacaoDasDecisoes(ICifradorDeTextoSensivel cifrador, IDecisoesDaHomologacaoRepository decisoes,
    IGravacaoDosDadosCalculadosDoEnquadramento calculados, IUserContext usuario, IUnitOfWork unidade)
{
    internal async Task<Result<ReciboDasDecisoesDto>> GravarAsync(PedidoDaDecisao pedido, CondicoesDoAto condicoes,
        InscricoesAptas aptas, AtoAutorizadoDaBanca ato, DateTimeOffset instante, CancellationToken ct)
    {
        if (aptas.CalculadosAGravar.Count > 0 && (await calculados.GravarAsync(aptas.CalculadosAGravar, instante, ct).ConfigureAwait(false)).Count > 0)
        {
            unidade.DescartarAlteracoesNaoSalvas();
            return Result<ReciboDasDecisoesDto>.Failure(Conflito());
        }
        TextoSensivel? texto = pedido.TextoParaGravar();
        TextoSensivelCifrado? cifrado = texto is null ? null : await cifrador.CifrarAsync(texto, ct).ConfigureAwait(false);
        AutoriaDoRegistro autoria = new AutoriaDoRegistro(usuario.UserId!, usuario.NomeCompleto, instante);
        DecisaoDaBanca parecer = new DecisaoDaBanca(pedido.Resultado!.Value, pedido.MotivoId, cifrado);
        AdicionarDecisoes(condicoes, aptas, ato, autoria, parecer);
        return Result<ReciboDasDecisoesDto>.Success(new(aptas.Aptas.Count, instante));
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

    internal static DomainError Conflito() => new("uniplus.concorrencia.conflito", "A inscrição mudou antes de o parecer ser registrado. Repita a operação.");
}
