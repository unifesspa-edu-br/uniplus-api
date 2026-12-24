namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static ParecerVigenteNoCadastroAbertoTests;

public sealed class UltimaDevolucaoNoCadastroAbertoTests
{
    private const string Motivo = "Confira de novo a data do documento.";
    private static readonly DateTimeOffset DevolvidaEm = new(2027, 2, 4, 12, 0, 0, TimeSpan.Zero);
    private static readonly PessoaDaBanca Presidente = new("emissor-de-teste", "presidente", "Presidente de teste");
    private static readonly PermissaoSelecao[] DeQuemAvalia = [PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConsultar];

    [Fact]
    public async Task Handle_CadastroDevolvido_MostraAQuemConduzOMotivoEQuemDevolveu()
    {
        CenarioDaConsultaDosCadastros cenario = new([.. DeQuemAvalia, PermissaoSelecao.AvaliacoesConduzir]);
        CadastroRecebido cadastro = Devolvido(cenario);
        DesignacaoNaBanca daPresidente = cenario.Designar(Presidente);
        cenario.Designacoes.ObterEmExercicioAsync(cenario.Banca.Id, new(Presidente.Emissor, Presidente.ContaId), DevolvidaEm, Arg.Any<CancellationToken>())
            .Returns(daPresidente);

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        aberto.ParecerVigente.Should().BeNull();
        aberto.UltimaDevolucao.Should().Be(new UltimaDevolucaoDto(DevolvidaEm, Motivo) { DevolvidaPor = new(daPresidente.Id, Presidente.Nome) });
    }

    [Fact]
    public async Task Handle_CadastroDevolvido_MostraAQuemAvaliaSoOInstanteEOMotivo()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        CadastroRecebido cadastro = Devolvido(cenario);

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        JsonElement devolucao = JsonSerializer.SerializeToElement(aberto, JsonSerializerOptions.Web).GetProperty("ultimaDevolucao");
        devolucao.EnumerateObject().Select(static campo => campo.Name).Should().BeEquivalentTo("devolvidaEm", "justificativa");
        devolucao.GetProperty("justificativa").GetString().Should().Be(Motivo);
        JsonSerializer.Serialize(aberto, JsonSerializerOptions.Web).Should().NotContain(Presidente.ContaId);
    }

    [Fact]
    public async Task Handle_NovoParecerDepoisDaDevolucao_NaoMostraADevolucao()
    {
        CenarioDaConsultaDosCadastros cenario = new([.. DeQuemAvalia, PermissaoSelecao.AvaliacoesConduzir]);
        CadastroRecebido cadastro = Receber(cenario);
        ParecerDaBanca devolvido = Registrar(cenario, cadastro.Avaliacao);
        Devolver(cenario, cadastro.Avaliacao);
        Registrar(cenario, cadastro.Avaliacao, devolvido);

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        aberto.ParecerVigente!.Numero.Should().Be(2);
        JsonSerializer.SerializeToElement(aberto, JsonSerializerOptions.Web).TryGetProperty("ultimaDevolucao", out _).Should().BeFalse();
    }

    [Fact]
    public async Task Handle_CadastroNuncaDevolvido_NaoMostraDevolucao()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        CadastroRecebido cadastro = Receber(cenario);

        (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!.UltimaDevolucao.Should().BeNull();
    }

    internal static CadastroRecebido Devolvido(CenarioDaConsultaDosCadastros cenario)
    {
        CadastroRecebido cadastro = Receber(cenario);
        Registrar(cenario, cadastro.Avaliacao);
        Devolver(cenario, cadastro.Avaliacao);
        return cadastro;
    }

    internal static void Devolver(CenarioDaConsultaDosCadastros cenario, AvaliacaoDaConvocacao avaliacao)
    {
        DevolucaoDaAvaliacao devolucao = avaliacao.Devolver(
            Guid.CreateVersion7(), Presidente, TextoSensivelCifrado.Reidratar([1]), DevolvidaEm).Value!;
        cenario.Avaliacoes.ObterUltimaDevolucaoAsync(avaliacao.Id, Arg.Any<CancellationToken>()).Returns(devolucao);
        cenario.Cifrador.DecifrarDevolucaoAsync(devolucao.Id, devolucao.Justificativa, Arg.Any<CancellationToken>())
            .Returns(new ConteudoDaDevolucao(devolucao.Id, TextoSensivel.Criar(Motivo)));
    }
}
