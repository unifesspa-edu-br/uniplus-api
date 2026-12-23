namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>A configuração em vigor é lida uma vez para o parecer e outra para a devolução.</summary>
public sealed class FalhasDosImpedimentosNoCadastroAbertoTests
{
    private static readonly PermissaoSelecao[] DeQuemConduz =
        [PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConsultar, PermissaoSelecao.AvaliacoesConduzir];

    [Fact(DisplayName = "Sem ler o que impede o parecer, a abertura falha e nem lê o que impede a devolução")]
    public async Task Abrir_FalhaNaLeituraDoParecer_NaoLeADevolucao()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemConduz);

        Result<CadastroAbertoDto> aberto = await AbrirAsync(cenario, vigenteParaOParecer: false);

        aberto.IsFailure.Should().BeTrue();
        await LeiturasDaVigenteAsync(cenario, 1);
    }

    [Fact(DisplayName = "Sem ler só o que impede a devolução, a abertura também falha")]
    public async Task Abrir_FalhaSoNaLeituraDaDevolucao_Falha()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemConduz);

        Result<CadastroAbertoDto> aberto = await AbrirAsync(cenario, vigenteParaOParecer: true);

        aberto.IsFailure.Should().BeTrue();
        await LeiturasDaVigenteAsync(cenario, 2);
    }

    [Fact(DisplayName = "Na banca que só confere, o cadastro abre sem ler o que impede o parecer nem a devolução")]
    public async Task Abrir_NaPreAnalise_NaoLeImpedimentos()
    {
        CenarioDaConsultaDosCadastros cenario = new(BancaDePreAnaliseDeTeste.Criar(), DeQuemConduz);

        CadastroAbertoDto aberto = (await AbrirAsync(cenario, vigenteParaOParecer: false)).Value!;

        aberto.ImpedimentosDoParecer.Should().BeNull();
        aberto.ImpedimentosDaDevolucao.Should().BeNull();
        await LeiturasDaVigenteAsync(cenario, 0);
    }

    // Só a primeira leitura da configuração em vigor pode dar certo; as seguintes não a encontram.
    private static async Task<Result<CadastroAbertoDto>> AbrirAsync(CenarioDaConsultaDosCadastros cenario, bool vigenteParaOParecer)
    {
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar(), cenario.Designacao);
        VersaoConfiguracao? primeira = vigenteParaOParecer ? cenario.Processo.Vigente : null;
        cenario.Processo.Processos.ObterVersaoVigenteAsync(default, default, default).ReturnsForAnyArgs(primeira, (VersaoConfiguracao?)null);
        return await cenario.AbrirAsync(cadastro.Avaliacao.Id);
    }

    private static Task<VersaoConfiguracao?> LeiturasDaVigenteAsync(CenarioDaConsultaDosCadastros cenario, int vezes) =>
        cenario.Processo.Processos.ReceivedWithAnyArgs(vezes).ObterVersaoVigenteAsync(default, default, default);
}
