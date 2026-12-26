namespace Unifesspa.UniPlus.Selecao.Application.Services.ConfirmacaoDoEmail;

using System.Text.Json;

using Convocacoes;

using Domain.Entities;
using Domain.Enums;
using Domain.Interfaces;
using Domain.ValueObjects;

using DTOs;

using Kernel.Domain.CodigosDeContrato;
using Kernel.Results;

using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>O que o formulário da convocação mostra sobre a confirmação do endereço.</summary>
public sealed class LeituraDaConfirmacaoDoEmail(
    IConfirmacaoDoEmailDaBancaRepository confirmacoes,
    IPreenchimentoDaConvocacaoRepository preenchimentos,
    AberturaDoFormularioDaConvocacao abertura,
    IOptions<ConfirmacaoDoEmailDaBancaOptions> opcoes,
    TimeProvider relogio)
{
    private const string DadoDoEmailDaInscricao = "EMAIL";

    /// <summary>Abre o formulário e acrescenta a situação da confirmação quando a abertura é aceita.</summary>
    public async Task<Result<FormularioDaConvocacaoDto>> AbrirFormularioAsync(FormularioDeUmaConvocacao pedido, CancellationToken cancellationToken)
    {
        Result<FormularioDaConvocacaoDto> aberto = await abertura.AbrirAsync(pedido, cancellationToken).ConfigureAwait(false);
        return aberto.IsFailure ? aberto : Result<FormularioDaConvocacaoDto>.Success(aberto.Value! with
        {
            ConfirmacaoDoEmail = await LerAsync(pedido, aberto.Value!.Respostas, cancellationToken).ConfigureAwait(false),
        });
    }

    /// <summary>Se o formulário, na versão fixada na chamada, tem o campo do endereço.</summary>
    public static bool PedeOEndereco(FormularioDeUmaConvocacao pedido)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        return pedido.Convocacao.Versao.Lida.Configuracao.Coleta.Itens.Any(item =>
            item.FormularioId == pedido.Pedido.Formulario.Id
            && string.Equals(item.DadoCodigo, EnderecoDoGmail.CodigoDoDado, StringComparison.Ordinal));
    }

    /// <summary>Nulo quando o formulário não tem o campo.</summary>
    public async Task<ConfirmacaoDoEmailDto?> LerAsync(
        FormularioDeUmaConvocacao pedido, IReadOnlyDictionary<string, JsonElement> respostas, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(respostas);
        if (!PedeOEndereco(pedido))
        {
            return null;
        }

        CodigosDoEmailDaConvocacao codigos = new(await confirmacoes
            .ListarDaConvocacaoAsync(pedido.Convocacao.Convocacao.Id, cancellationToken).ConfigureAwait(false));

        return Montar(pedido, codigos, Texto(respostas, EnderecoDoGmail.CodigoDoDado), EnderecoSugerido(pedido));
    }

    /// <summary>A situação sobre o que está gravado no formulário, depois de pedir ou digitar o código.</summary>
    public async Task<ConfirmacaoDoEmailDto?> LerDoGravadoAsync(FormularioDeUmaConvocacao pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        PreenchimentoDoCandidato guardado = await preenchimentos.ObterConteudoAsync(pedido.Inscricao.Id,
            [pedido.Pedido.Formulario.Codigo.Valor], pedido.Convocacao.Convocacao.Id, cancellationToken).ConfigureAwait(false);

        return await LerAsync(pedido, guardado.Respostas, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>A resposta de quem pediu ou digitou o código, que só chega aqui num formulário com o campo.</summary>
    public async Task<Result<ConfirmacaoDoEmailDto>> ResponderAsync(FormularioDeUmaConvocacao pedido, CancellationToken cancellationToken) =>
        Result<ConfirmacaoDoEmailDto>.Success((await LerDoGravadoAsync(pedido, cancellationToken).ConfigureAwait(false))!);

    private ConfirmacaoDoEmailDto Montar(
        FormularioDeUmaConvocacao pedido, CodigosDoEmailDaConvocacao codigos, string? endereco, string? sugerido)
    {
        ConfirmacaoDoEmailDaBancaOptions configuracao = opcoes.Value;
        DateTimeOffset agora = relogio.GetUtcNow();
        DateTimeOffset? liberacao = codigos.ProximoPedidoAPartirDe(agora, configuracao.Intervalo, configuracao.LimiteEm24Horas);
        SituacaoDaConfirmacaoDoEmail situacao = SituacaoDe(codigos, endereco);

        return new(
            EnderecoDoGmail.CodigoDoDado,
            new(situacao.Codigo(), situacao.Rotulo()),
            new(configuracao.Pedido().Codigo(), configuracao.Pedido().Rotulo()),
            UltimoPedido(codigos.Ultimo, agora),
            sugerido,
            liberacao,
            liberacao is { } quando ? SegundosAte(quando, agora) : null,
            pedido.Pedido.Prazo.Fim);
    }

    private static SituacaoDaConfirmacaoDoEmail SituacaoDe(CodigosDoEmailDaConvocacao codigos, string? endereco) =>
        string.IsNullOrWhiteSpace(endereco) ? SituacaoDaConfirmacaoDoEmail.NaoInformado
        : codigos.EstaConfirmado(endereco) ? SituacaoDaConfirmacaoDoEmail.Confirmado
        : SituacaoDaConfirmacaoDoEmail.AguardandoConfirmacao;

    private static PedidoDeCodigoDto? UltimoPedido(ConfirmacaoDoEmailDaBanca? ultimo, DateTimeOffset agora) =>
        ultimo is null
            ? null
            : new(ultimo.Endereco, ultimo.ConfirmadoEm is not null, ultimo.VenceEm, SegundosAte(ultimo.VenceEm, agora),
                ultimo.TentativasRestantes);

    private static int SegundosAte(DateTimeOffset instante, DateTimeOffset agora) =>
        Math.Max(0, (int)Math.Ceiling((instante - agora).TotalSeconds));

    // O e-mail foi respondido na inscrição, e não num formulário de convocação.
    private static string? EnderecoSugerido(FormularioDeUmaConvocacao pedido) =>
        EnderecoDoGmail.Ler(Texto(pedido.Inscricao.Formulario.Preenchimento.Respostas, DadoDoEmailDaInscricao))?.Valor;

    private static string? Texto(IReadOnlyDictionary<string, JsonElement> respostas, string dado) =>
        respostas.TryGetValue(dado, out JsonElement resposta) && resposta.ValueKind == JsonValueKind.String
            ? resposta.GetString()
            : null;
}
