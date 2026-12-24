namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static ParecerVigenteNoCadastroAbertoTests;
using static UltimaDevolucaoNoCadastroAbertoTests;

/// <summary>A resposta de cada item de conferência depois que o cadastro é devolvido para nova análise.</summary>
public sealed class RespostasNoCadastroDevolvidoTests
{
    private static readonly DateTimeOffset Redistribuido = new(2027, 2, 5, 12, 0, 0, TimeSpan.Zero);
    private static readonly PessoaDaBanca OutraPessoa = new("emissor-de-teste", "outra", "Outra pessoa de teste");
    private static readonly PermissaoSelecao[] DeQuemAvalia = [PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConsultar];

    [Fact]
    public async Task Handle_DevolvidoComAMesmaPessoa_TrazSoAsRespostasDosItensQueElaVe()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        CadastroRecebido cadastro = Devolvido(cenario);

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        ItemAConferirDto item = aberto.ItensDeConferencia.Should().ContainSingle().Subject;
        (item.Chave, item.Resposta).Should().Be((ItemVisivel, "ATENDIDO"));
        JsonSerializer.Serialize(aberto, JsonSerializerOptions.Web).Should()
            .NotContain("parecerVigente").And.NotContain("Aceito.").And.NotContain(ItemQueNaoApareceMais);
        await cenario.Cifrador.DidNotReceive().DecifrarAsync(Arg.Any<ParecerDaBanca>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_DevolvidoVistoPorQuemSoConduz_NaoTrazAsRespostasNemAsDecifra()
    {
        CenarioDaConsultaDosCadastros cenario = new([.. DeQuemAvalia, PermissaoSelecao.AvaliacoesConduzir]);
        CadastroRecebido cadastro = Devolvido(cenario);
        cenario.Designacao = cenario.Designar(OutraPessoa);

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        aberto.UltimaDevolucao.Should().NotBeNull();
        await ConferirSemRespostaAsync(cenario, aberto);
    }

    [Fact]
    public async Task Handle_DevolvidoERedistribuido_NaoTrazAsRespostasAQuemORecebeu()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        CadastroRecebido cadastro = Devolvido(cenario);
        cenario.Designacao = cenario.Designar(OutraPessoa);
        Redistribuir(cadastro.Avaliacao, cenario.Designacao);

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        await ConferirSemRespostaAsync(cenario, aberto);
    }

    [Fact]
    public async Task Handle_DevolvidoERedistribuidoDeVoltaAMesmaPessoa_NaoTrazAsRespostas()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        CadastroRecebido cadastro = Devolvido(cenario);
        Redistribuir(cadastro.Avaliacao, cenario.Designar(OutraPessoa));
        Redistribuir(cadastro.Avaliacao, cenario.Designacao!);

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        await ConferirSemRespostaAsync(cenario, aberto);
    }

    [Fact]
    public async Task Handle_NovoParecerDepoisDaDevolucao_TrazAsRespostasDele()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        CadastroRecebido cadastro = Receber(cenario);
        ParecerDaBanca devolvido = Registrar(cenario, cadastro.Avaliacao);
        Devolver(cenario, cadastro.Avaliacao);
        Registrar(cenario, cadastro.Avaliacao, devolvido, "NAO_ATENDIDO");

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        aberto.ParecerVigente!.Numero.Should().Be(2);
        aberto.ItensDeConferencia.Should().ContainSingle().Which.Resposta.Should().Be("NAO_ATENDIDO");
    }

    private static void Redistribuir(AvaliacaoDaConvocacao avaliacao, DesignacaoNaBanca destino) =>
        avaliacao.Atribuir(destino, OutraPessoa, TextoSensivelCifrado.Reidratar([1]), Redistribuido).IsSuccess.Should().BeTrue();

    private static async Task ConferirSemRespostaAsync(CenarioDaConsultaDosCadastros cenario, CadastroAbertoDto aberto)
    {
        aberto.ItensDeConferencia.Should().ContainSingle().Which.Resposta.Should().BeNull();
        await cenario.Cifrador.DidNotReceive().DecifrarMarcacoesAsync(
            Arg.Any<Guid>(), Arg.Any<ConteudoCifradoDasMarcacoes>(), Arg.Any<CancellationToken>());
    }
}
