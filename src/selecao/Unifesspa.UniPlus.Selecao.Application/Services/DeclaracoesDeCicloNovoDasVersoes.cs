namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Abstractions;

using Queries.ProdutosPrevistos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Lê, das versões publicadas do processo até a vigente lida, os itens para os quais a retificação que criou a versão
/// declarou novo resultado, e os liga à ordem de registro do ato dessa retificação.
/// </summary>
/// <remarks>
/// Cada retificação grava só os ciclos que ela abre; o ciclo vigente se calcula juntando as declarações das versões até a
/// vigente. Versão posterior à vigente lida não vale: se o relógio recuar, ela não pode abrir ciclo. Versão que não se lê,
/// ou cuja retificação não está no registro de atos, falha: nunca se responde "nenhum ciclo novo" por não ter conseguido
/// ler. A primeira versão não tem o bloco da retificação e não declara nada. As versões são lidas antes dos atos, para que
/// o ato de toda versão lida esteja na lista de atos lida depois.
/// </remarks>
public sealed class DeclaracoesDeCicloNovoDasVersoes(IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope registroCodecs)
{
    internal static Result<IReadOnlyList<CicloNovoDeclaradoNaVersao>> Ligar(
        IReadOnlyList<DeclaracaoLidaDaVersao> lidas, IReadOnlyList<AtoDoProcesso> atos)
    {
        List<CicloNovoDeclaradoNaVersao> declaracoes = [];
        foreach (DeclaracaoLidaDaVersao lida in lidas)
        {
            AtoDoProcesso? criador = atos.FirstOrDefault(a => a.Id == lida.AtoCriadorId);
            if (criador is null)
            {
                return Result<IReadOnlyList<CicloNovoDeclaradoNaVersao>>.Failure(AtoCriadorAusente(lida.NumeroDaVersao));
            }

            declaracoes.AddRange(lida.Itens.Select(item => new CicloNovoDeclaradoNaVersao(item, criador.OrdemDeRegistro)));
        }

        return Result<IReadOnlyList<CicloNovoDeclaradoNaVersao>>.Success(declaracoes);
    }

    internal async Task<Result<IReadOnlyList<DeclaracaoLidaDaVersao>>> LerAsync(
        Guid processoSeletivoId, int numeroDaVersaoVigente, CancellationToken cancellationToken)
    {
        IReadOnlyList<VersaoConfiguracao> versoes = await processos
            .ObterVersoesAsync(processoSeletivoId, cancellationToken)
            .ConfigureAwait(false);

        return DasVersoesAteAVigente([.. versoes.Where(v => v.NumeroVersao <= numeroDaVersaoVigente)]);
    }

    private Result<IReadOnlyList<DeclaracaoLidaDaVersao>> DasVersoesAteAVigente(IReadOnlyList<VersaoConfiguracao> versoes)
    {
        List<DeclaracaoLidaDaVersao> lidas = [];
        foreach (VersaoConfiguracao versao in versoes)
        {
            Result<IReadOnlyList<DeclaracaoLidaDaVersao>> daVersao = DaVersao(versao);
            if (daVersao.IsFailure)
            {
                return daVersao;
            }

            lidas.AddRange(daVersao.Value!);
        }

        return Result<IReadOnlyList<DeclaracaoLidaDaVersao>>.Success(lidas);
    }

    private Result<IReadOnlyList<DeclaracaoLidaDaVersao>> DaVersao(VersaoConfiguracao versao)
    {
        Result<EnvelopeReidratado> envelope = registroCodecs.Reidratar(versao);
        if (envelope.IsFailure)
        {
            return Result<IReadOnlyList<DeclaracaoLidaDaVersao>>.Failure(envelope.Error!);
        }

        IReadOnlyList<IdentidadeDoItemDoEdital> itens = envelope.Value!.Retificacao?.CiclosNovos ?? [];

        return Result<IReadOnlyList<DeclaracaoLidaDaVersao>>.Success(
            itens.Count == 0 ? [] : [new DeclaracaoLidaDaVersao(versao.NumeroVersao, versao.AtoCriadorId, itens)]);
    }

    private static DomainError AtoCriadorAusente(int numeroDaVersao) => new(
        ErrosCodecEnvelope.EnvelopeIncoerenteComAVersao,
        $"A versão {numeroDaVersao} declara novo resultado, mas o ato da retificação que a criou não está no registro de atos do processo.");
}
