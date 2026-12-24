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

/// <summary>
/// O que quem publica confere antes do resultado de uma chamada: quantas avaliações cada banca concluiu, quantas pessoas não concluíram o envio,
/// quantas ainda esperam ir às bancas e o prazo de recurso que a publicação abriria. Só quantidades: nenhum dado de pessoa sai daqui. O
/// número de consultas ao banco não muda com o de pessoas, só com o de modalidades em que foram convocadas. Não confere acesso: quem chama já
/// autorizou.
/// </summary>
public sealed class ConferenciaDoResultadoPreliminar(
    LocalizacaoDaChamada localizacao, LeituraDosCiclosDosItens leituraDosCiclos, ContagensDaChamada contagensDaChamada,
    ConferenciaDoQueImpedeOResultado impedimentos, PrazoPrevistoDoRecurso prazos, IVerificadorDeAcesso verificador)
{
    public async Task<Result<ConferenciaDoResultadoPreliminarDto>> ObterAsync(
        ObterResultadoPreliminarDaChamadaQuery pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        Result<ChamadaLocalizada> chamada = await localizacao
            .LocalizarAsync(pedido.ProcessoSeletivoId, pedido.FaseId, pedido.ChamadaId, pedido.ProdutoId, cancellationToken).ConfigureAwait(false);

        return chamada.IsFailure ? Falha(chamada.Error!) : await DaChamadaAsync(chamada.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ConferenciaDoResultadoPreliminarDto>> DaChamadaAsync(ChamadaLocalizada chamada, CancellationToken cancellationToken)
    {
        Result<FormulariosDaChamada> envio = FormulariosDaConvocacao.DaChamada(PedidoDaChamada.De(chamada.Chamada), chamada.Origem.Versoes);
        Result<PrazoDaPublicacao> prazo = prazos.Calcular(chamada.Item, chamada.Origem.Instante);
        if ((envio.Error ?? prazo.Error) is { } erroDoEdital)
        {
            return Falha(erroDoEdital);
        }

        Result<CiclosDosItensDoEdital> ciclos = await leituraDosCiclos
            .LerAsync(chamada.Origem.ProcessoId, chamada.Origem.NumeroDaVersaoVigente, cancellationToken).ConfigureAwait(false);

        if (ciclos.IsFailure) return Falha(ciclos.Error!);
        return await ComOQueImpedeAsync(chamada, envio.Value!, ciclos.Value!, prazo.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ConferenciaDoResultadoPreliminarDto>> ComOQueImpedeAsync(ChamadaLocalizada chamada,
        FormulariosDaChamada envio, CiclosDosItensDoEdital ciclos, PrazoDaPublicacao prazo, CancellationToken cancellationToken)
    {
        Result<Contagens> contagens = await contagensDaChamada.ContarAsync(chamada, envio, cancellationToken).ConfigureAwait(false);
        if (contagens.IsFailure) return Falha(contagens.Error!);
        Result<SituacaoDoResultado> situacao = await impedimentos.ConferirAsync(chamada, envio, cancellationToken).ConfigureAwait(false);
        if (situacao.IsFailure) return Falha(situacao.Error!);
        bool podeVerPessoas = await PodeVerPessoasAsync(chamada.Origem, cancellationToken).ConfigureAwait(false);
        return Result<ConferenciaDoResultadoPreliminarDto>.Success(Montar(chamada, envio, ciclos, contagens.Value!) with
        {
            ContaPodeVerPessoas = podeVerPessoas,
            PrazoPrevisto = prazo.Previsto,
            Impedimentos = [.. situacao.Value!.Impedimentos.Concat(prazo.Recusas)
                .Select(static recusa => new ImpedimentoDoResultadoDto(recusa.Error.Code, recusa.Error.Message))],
        });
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
