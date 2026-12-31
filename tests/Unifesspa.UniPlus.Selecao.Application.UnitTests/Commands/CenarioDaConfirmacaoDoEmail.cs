namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ConfirmacaoDoEmail;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A candidata convocada a quem o formulário pede o endereço da entrevista por videoconferência.</summary>
internal sealed partial class CenarioDaConfirmacaoDoEmail
{
    internal const string Endereco = "fernanda.drumond@gmail.com";

    private readonly CenarioDoRascunhoDaConvocacao _convocacao;
    private readonly List<ConfirmacaoDoEmailDaBanca> _pedidos = [];
    private readonly IResumoDoCodigoDoEmail _resumo = Substitute.For<IResumoDoCodigoDoEmail>();

    internal CenarioDaConfirmacaoDoEmail(bool comOCampo = true)
    {
        _convocacao = new CenarioDoRascunhoDaConvocacao(FormularioDaInscricaoDeTeste.EnvelopeCom(new FormularioDaInscricaoDeTeste(
            CenarioDoRascunhoDaConvocacao.Formulario, Obrigatorio: true,
            comOCampo ? [CenarioDoRascunhoDaConvocacao.Dado, EnderecoDoGmail.CodigoDoDado] : [CenarioDoRascunhoDaConvocacao.Dado], [])));
        Confirmacoes.ListarDaConvocacaoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(_ => [.. _pedidos]);
        PedidosDeEmail.ConverterAsync(Arg.Any<IEnumerable<object>>(), Arg.Any<CancellationToken>())
            .Returns(chamada => chamada.Arg<IEnumerable<object>>().ToList());
        Confirmacoes.AdicionarAsync(Arg.Do<ConfirmacaoDoEmailDaBanca>(_pedidos.Add), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        _resumo.ResumirAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(chamada => SHA256.HashData(Encoding.UTF8.GetBytes($"{chamada.ArgAt<Guid>(0)}:{chamada.ArgAt<string>(1)}")));
    }

    internal IConfirmacaoDoEmailDaBancaRepository Confirmacoes => _convocacao.Confirmacoes;

    internal ITravaDaInscricao Trava { get; } = Substitute.For<ITravaDaInscricao>();

    internal IAgendaDasBancasRepository Agenda { get; } = Substitute.For<IAgendaDasBancasRepository>();

    internal IRegistroDePedidosDeEmail PedidosDeEmail { get; } = Substitute.For<IRegistroDePedidosDeEmail>();

    internal ConfirmacaoDoEmailDaBancaOptions Opcoes { get; } = new() { PedidoDeConfirmacao = "OPCIONAL" };

    internal DateTimeOffset Agora
    {
        get => _convocacao.Agora;
        set => _convocacao.Agora = value;
    }

    internal IReadOnlyList<ConfirmacaoDoEmailDaBanca> Pedidos => _pedidos;

    internal CenarioDoRascunhoDaConvocacao Convocacao => _convocacao;

    /// <summary>O endereço que está salvo no formulário.</summary>
    internal void Salvar(string endereco) => _convocacao.Preenchimentos
        .ObterConteudoAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
        .Returns(PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null),
            new Dictionary<string, JsonElement>(StringComparer.Ordinal) { [EnderecoDoGmail.CodigoDoDado] = JsonSerializer.SerializeToElement(endereco) },
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []));

    internal async Task<Result<IReadOnlyList<object>>> PedirAsync(string? endereco = Endereco) =>
        await new PedidoDeCodigoDaConvocacao(Abertura(), Confirmacoes, Trava, Emissao(), Options.Create(Opcoes), Relogio())
            .PedirAsync(await FormularioAsync(), endereco, _convocacao.Usuario, CancellationToken.None);

    /// <summary>Pede o código e o devolve como a candidata o lê no e-mail.</summary>
    internal async Task<string> ReceberCodigoAsync(string endereco = Endereco)
    {
        Result<IReadOnlyList<object>> enviado = await PedirAsync(endereco);
        return Codigo().Match(((EnviarEmail)enviado.Value!.Single()).CorpoTexto).Value;
    }

    internal async Task<Result<ResultadoDaConfirmacaoDoEmail>> ConfirmarAsync(string? codigo) =>
        await new ConferenciaDoCodigoDaConvocacao(Abertura(), Confirmacoes, Trava, _resumo, _convocacao.UnidadeDeTrabalho, Relogio())
            .ConferirAsync(await FormularioAsync(), codigo, _convocacao.Usuario, CancellationToken.None);

    internal async Task<(Result<ConfirmacaoDoEmailDto> Resposta, IEnumerable<object> Mensagens)> ConfirmarPeloHandlerAsync(string codigo)
    {
        var conferencia = new ConferenciaDoCodigoDaConvocacao(Abertura(), Confirmacoes, Trava, _resumo, _convocacao.UnidadeDeTrabalho, Relogio());
        var leitura = new LeituraDaConfirmacaoDoEmail(Confirmacoes, _convocacao.Preenchimentos, _convocacao.Abertura(), Options.Create(Opcoes), Relogio());
        var handler = new ConfirmarEmailDaBancaCommandHandler(new AcessoAoCodigoDoEmail(_convocacao.Processos, _convocacao.Acesso()), conferencia, leitura, Agenda, Relogio());
        return await handler.Handle(new(_convocacao.ProcessoId, new(_convocacao.ConvocacaoId, CenarioDoRascunhoDaConvocacao.Formulario), new(codigo)),
            _convocacao.Usuario, CancellationToken.None);
    }

    internal async Task<ConfirmacaoDoEmailDto?> LerAsync() => await new LeituraDaConfirmacaoDoEmail(
            Confirmacoes, _convocacao.Preenchimentos, _convocacao.Abertura(), Options.Create(Opcoes), Relogio())
        .LerDoGravadoAsync(await FormularioAsync(), CancellationToken.None);

    private EmissaoDoCodigoDoEmail Emissao() =>
        new(Confirmacoes, _resumo, PedidosDeEmail, _convocacao.UnidadeDeTrabalho, Options.Create(Opcoes), Relogio());

    private AberturaDoPreenchimentoDaConvocacao Abertura() =>
        new(_convocacao.Preenchimentos, new RelogioDoEnvio(Relogio(), DivulgacaoDeTeste.Fuso()));

    private RelogioFixo Relogio() => new(Agora);

    private async Task<FormularioDeUmaConvocacao> FormularioAsync() => (await _convocacao.Acesso().ObterFormularioAsync(
        _convocacao.ProcessoId, new(_convocacao.ConvocacaoId, CenarioDoRascunhoDaConvocacao.Formulario), _convocacao.Usuario,
        CancellationToken.None)).Value!;

    [GeneratedRegex("[0-9]{8}")]
    private static partial Regex Codigo();
}
