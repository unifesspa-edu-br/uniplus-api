namespace Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Confere se o cadastro já pode ficar com uma pessoa da banca, conforme o que a banca faz. A que confere e pede reenvio só recebe o cadastro
/// de quem já enviou, e enquanto o prazo do formulário deixa reenviar. A que decide só o recebe depois do
/// fim do período de envio.
/// </summary>
/// <remarks>Quem chama já tomou os bloqueios do cadastro: o instante e todas as leituras daqui vêm depois deles.</remarks>
public sealed class ConferenciaDoMomentoDeAssumir(
    FormulariosDaBancaNaConvocacao formularios, IPreenchimentoDaConvocacaoRepository preenchimentos,
    InicioDaAnaliseDaConvocacao inicioDaAnalise)
{
    /// <summary>
    /// As recusas pelo momento, na ordem do contrato. <paramref name="banca"/> é a da versão que a chamada do cadastro segue. Falha quando o
    /// período de envio não pode ser lido.
    /// </summary>
    /// <exception cref="InvalidOperationException">Uma versão da configuração do processo não pôde ser lida.</exception>
    internal async Task<Result<IReadOnlyList<DomainError>>> ConferirAsync(Guid processoId, BancaDaEtapa banca, CadastroNaBanca cadastro,
        DateTimeOffset instante, CancellationToken cancellationToken) =>
        banca.Tipo.Papel == PapelDaBanca.ConfereEPedeReenvio
            ? Result<IReadOnlyList<DomainError>>.Success(
                await DeQuemPedeReenvioAsync(processoId, banca, cadastro, instante, cancellationToken).ConfigureAwait(false))
            : await DeQuemDecideAsync(processoId, banca, cadastro.ChamadaId, instante, cancellationToken).ConfigureAwait(false);

    private async Task<Result<IReadOnlyList<DomainError>>> DeQuemDecideAsync(Guid processoId, BancaDaEtapa banca, Guid chamadaId,
        DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<InicioDaAnalise> inicio = await inicioDaAnalise
            .LerDaChamadaAsync(processoId, chamadaId, instante, cancellationToken).ConfigureAwait(false);
        return inicio.IsFailure
            ? Result<IReadOnlyList<DomainError>>.Failure(inicio.Error!)
            : Result<IReadOnlyList<DomainError>>.Success(inicio.Value!.RecusaPara(banca) is { } recusa ? [recusa] : []);
    }

    private async Task<IReadOnlyList<DomainError>> DeQuemPedeReenvioAsync(Guid processoId, BancaDaEtapa banca, CadastroNaBanca cadastro,
        DateTimeOffset instante, CancellationToken cancellationToken)
    {
        IReadOnlyList<FormularioDaChamada> conferidos = await formularios
            .ListarAsync(processoId, banca, cadastro.InscricaoId, cadastro.ConvocacaoId, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao> situacoes = await preenchimentos
            .ListarSituacoesAsync(cadastro.InscricaoId, cancellationToken).ConfigureAwait(false);
        return Recusas(conferidos, situacoes, cadastro.ConvocacaoId, instante);
    }

    /// <summary>
    /// As recusas pelo momento de cada cadastro da banca de pré-análise, por avaliação, na ordem do contrato. As convocações, as versões e as
    /// situações dos formulários de todos são lidas uma só vez.
    /// </summary>
    /// <exception cref="InvalidOperationException">Uma versão da configuração do processo não pôde ser lida.</exception>
    internal async Task<IReadOnlyDictionary<Guid, IReadOnlyList<DomainError>>> ConferirDaPreAnaliseAsync(Guid processoId,
        IReadOnlyCollection<(CadastroNaBanca Cadastro, BancaDaEtapa Banca)> cadastros, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        if (cadastros.Count == 0) return new Dictionary<Guid, IReadOnlyList<DomainError>>();
        IReadOnlyDictionary<Guid, ConvocacaoDaPessoa> lidas = await formularios.ListarDasConvocacoesAsync(
            processoId, [.. cadastros.Select(static item => item.Cadastro)], cancellationToken).ConfigureAwait(false);
        IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao> situacoes = await preenchimentos.ListarSituacoesDasConvocacoesAsync(
            [.. cadastros.Select(static item => item.Cadastro.ConvocacaoId)], cancellationToken).ConfigureAwait(false);
        return cadastros.ToDictionary(static item => item.Cadastro.Avaliacao.Id, item => (IReadOnlyList<DomainError>)Recusas(
            lidas.TryGetValue(item.Cadastro.ConvocacaoId, out ConvocacaoDaPessoa? lida)
                ? FormulariosDaBancaNaConvocacao.DaProdutora(lida, item.Banca)
                : [],
            situacoes, item.Cadastro.ConvocacaoId, instante));
    }

    private static List<DomainError> Recusas(IReadOnlyList<FormularioDaChamada> conferidos,
        IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao> situacoes, Guid convocacaoId, DateTimeOffset instante)
    {
        HashSet<string> enviados = [.. situacoes
            .Where(situacao => situacao.ConvocacaoId == convocacaoId && situacao.Situacao == SituacaoDoPreenchimento.Enviado)
            .Select(static situacao => situacao.FormularioCodigo)];
        return Recusas(conferidos, [.. conferidos.Where(formulario => enviados.Contains(formulario.Formulario.Codigo.Valor))], instante);
    }

    // O prazo que importa é o do que foi enviado, porque só isso se confere: outro formulário ainda aberto, sem envio, não permite reenviar o
    // que já fechou. Sem nenhum envio, o prazo é o do que falta enviar.
    private static List<DomainError> Recusas(
        IReadOnlyList<FormularioDaChamada> conferidos, IReadOnlyList<FormularioDaChamada> enviados, DateTimeOffset instante)
    {
        IReadOnlyList<FormularioDaChamada> comPrazo = enviados.Count > 0 ? enviados : conferidos;
        List<DomainError> recusas = [];
        if (comPrazo.Count > 0 && comPrazo.All(formulario => formulario.Prazo.PosicaoDe(instante) == PosicaoNaJanela.Depois))
        {
            recusas.Add(PreAnaliseErrors.PrazoEncerrado());
        }

        if (enviados.Count == 0) recusas.Add(AvaliacaoDaConvocacaoErrors.SemEnvio());
        return recusas;
    }
}
