namespace Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Queries.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

/// <param name="ConfereALista">Falso quando o resultado já foi publicado ou ainda há o que concluir antes de a lista poder estar atual.</param>
internal sealed record OQueImpede(IReadOnlyList<DomainError> Recusas, PrazoPrevistoDoRecursoDto? Prazo, bool ConfereALista = false);

/// <summary>
/// O que quem publica confere antes do resultado de uma chamada: quantas avaliações cada banca concluiu, quantas pessoas não concluíram o envio,
/// quantas ainda esperam ir às bancas e o prazo de recurso que a publicação abriria. Das pessoas convocadas saem só quantidades. O
/// número de consultas ao banco não muda com o de pessoas, só com o de modalidades em que foram convocadas. Não confere acesso: quem chama já
/// autorizou.
/// </summary>
public sealed class ConferenciaDoResultadoPreliminar(
    LocalizacaoDaChamada localizacao, LeituraDosCiclosDosItens leituraDosCiclos, ContagensDaChamada contagensDaChamada,
    ConferenciaDoQueImpedeOResultado impedimentos, IVerificadorDeAcesso verificador, TimeProvider relogio,
    ComplementoDaConferenciaDaChamada complemento)
{
    public async Task<Result<ConferenciaDoResultadoPreliminarDto>> ObterAsync(
        ObterResultadoPreliminarDaChamadaQuery pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        Result<ChamadaLocalizada> chamada = await localizacao
            .LocalizarAsync(pedido.ProcessoSeletivoId, pedido.FaseId, pedido.ChamadaId, pedido.ProdutoId, relogio.GetUtcNow(), cancellationToken)
            .ConfigureAwait(false);

        return chamada.IsFailure ? Falha(chamada.Error!) : await DaChamadaAsync(chamada.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ConferenciaDoResultadoPreliminarDto>> DaChamadaAsync(ChamadaLocalizada chamada, CancellationToken cancellationToken)
    {
        Result<FormulariosDaChamada> envio = FormulariosDaConvocacao.DaChamada(PedidoDaChamada.De(chamada.Chamada), chamada.Origem.Versoes);
        if (envio.IsFailure) return Falha(envio.Error!);
        Result<CiclosDosItensDoEdital> ciclos = await leituraDosCiclos
            .LerAsync(chamada.Origem.ProcessoId, chamada.Origem.NumeroDaVersaoVigente, cancellationToken).ConfigureAwait(false);

        if (ciclos.IsFailure) return Falha(ciclos.Error!);
        return await ComOQueImpedeAsync(chamada, envio.Value!, ciclos.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ConferenciaDoResultadoPreliminarDto>> ComOQueImpedeAsync(
        ChamadaLocalizada chamada, FormulariosDaChamada envio, CiclosDosItensDoEdital ciclos, CancellationToken cancellationToken)
    {
        Result<Contagens> contagens = await contagensDaChamada.ContarAsync(chamada, envio, cancellationToken).ConfigureAwait(false);
        if (contagens.IsFailure) return Falha(contagens.Error!);
        Result<OQueImpede> impede = await OQueImpedeAsync(chamada, envio, ciclos, cancellationToken).ConfigureAwait(false);
        if (impede.IsFailure) return Falha(impede.Error!);
        ConferenciaDoResultadoPreliminarDto resposta = Montar(chamada, envio, ciclos, contagens.Value!) with
        {
            ContaPodeVerPessoas = await PodeVerPessoasAsync(chamada.Origem, cancellationToken).ConfigureAwait(false),
            PrazoPrevisto = impede.Value!.Prazo,
            Impedimentos = [.. impede.Value.Recusas.Select(static recusa => new ImpedimentoDoResultadoDto(recusa.Code, recusa.Message))],
        };
        return Result<ConferenciaDoResultadoPreliminarDto>.Success(
            await complemento.CompletarAsync(chamada, ciclos, resposta, impede.Value.ConfereALista, cancellationToken).ConfigureAwait(false));
    }

    // Publicado na chamada, nada do que falta importa: a recusa é uma só, e não há prazo a abrir.
    private async Task<Result<OQueImpede>> OQueImpedeAsync(
        ChamadaLocalizada chamada, FormulariosDaChamada envio, CiclosDosItensDoEdital ciclos, CancellationToken cancellationToken)
    {
        if (chamada.Item.JaPublicado(ciclos, chamada.Chamada.ChamadaId) is { } publicado)
        {
            return Result<OQueImpede>.Success(new([publicado], Prazo: null));
        }

        Result<SituacaoDoResultado> situacao = await impedimentos.ConferirAsync(chamada, envio, cancellationToken).ConfigureAwait(false);
        return situacao.IsFailure
            ? Result<OQueImpede>.Failure(situacao.Error!)
            : Result<OQueImpede>.Success(new(
                [.. situacao.Value!.Impedimentos.Concat(situacao.Value.DoItem).Select(static recusa => recusa.Error)],
                situacao.Value.Prazo.Previsto, ConfereALista: situacao.Value.Impedimentos.Count == 0));
    }

    private static ConferenciaDoResultadoPreliminarDto Montar(
        ChamadaLocalizada chamada, FormulariosDaChamada envio, CiclosDosItensDoEdital ciclos, Contagens contagens)
    {
        ItemDoResultado item = chamada.Item;
        ConfiguracaoDivulgacaoDto divulgacao = ProjecaoDosProdutosPrevistos.PoliticaDeDivulgacaoDaVersao(item.Versao.Configuracao);

        return new(chamada.Chamada.ChamadaId, chamada.Chamada.Numero, item.Fase.TipoFaseNome,
            item.Ciclo(ciclos, chamada.Chamada.ChamadaId).Numero, envio.FimDoEnvio(), item.Produto,
            new(chamada.Versao.Congelada.NumeroVersao, divulgacao.CamposPublicos, divulgacao.Justificativa),
            new BancasDoResultado(item, chamada.Origem.Versoes.NomeDaBancaDaUnidade).Com(contagens.PorBanca),
            chamada.InscricoesConvocadas.Count, ContaPodeVerPessoas: false)
        {
            SemEnvio = contagens.SemEnvio,
            InicioDaFase = chamada.Origem.InicioDaFase,
            Impedimentos = [],
            AguardamEncaminhamento = contagens.AguardamEncaminhamento,
        };
    }

    // Capacidade, que não se registra: a consulta das pessoas decide de novo e registra cada uma.
    private async Task<bool> PodeVerPessoasAsync(OrigemDaConsulta origem, CancellationToken cancellationToken) =>
        await verificador.PodeAsync(
                PermissaoSelecao.DadosSensiveisConsultar.Requisito,
                AcessoAoProcesso.ResourceDaInscricao(origem.Fase.UnidadeId, origem.ProcessoId, inscricaoId: null), cancellationToken)
            .ConfigureAwait(false) == ResultadoDoAcesso.Permitido;

    private static Result<ConferenciaDoResultadoPreliminarDto> Falha(DomainError erro) =>
        Result<ConferenciaDoResultadoPreliminarDto>.Failure(erro);
}
