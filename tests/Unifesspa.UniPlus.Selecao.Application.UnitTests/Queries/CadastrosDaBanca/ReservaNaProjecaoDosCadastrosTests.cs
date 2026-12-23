namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;

public sealed class ReservaNaProjecaoDosCadastrosTests
{
    [Fact]
    public async Task Projetar_VotacaoComPreAnaliseConcluida_NaoLeNemMostraReserva()
    {
        BancaDaEtapa banca = BancaQueAvaliaCadastrosDeTeste.Criar(modo: ModoDeDeliberacao.ColegiadaComVotacao);
        CenarioDaConsultaDosCadastros cenario = new(banca);
        BancaDaEtapa preAnalise = BancaDePreAnaliseDeTeste.Criar();
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar());
        cenario.Reader.ListarQuemConcluiuAPreAnaliseAsync(default!, default!, default).ReturnsForAnyArgs(
            [new QuemConcluiuAPreAnalise(cadastro.Encaminhamento.ConvocacaoId, preAnalise.Id,
                cenario.Designacao!.Pessoa.Emissor, cenario.Designacao.Pessoa.ContaId)]);
        cenario.Designacoes.ListarEmExercicioAsync(default!, default, default).ReturnsForAnyArgs([cenario.Designacao]);

        CadastroDaBancaDto item = await ProjetarAsync(cenario, cadastro, preAnalise, [cadastro.Encaminhamento.VersaoConfiguracaoId]);

        (item.Reservado, item.ReservadoAMim, item.ReservadoA).Should().Be((null, null, null));
        await cenario.Reader.DidNotReceiveWithAnyArgs().ListarQuemConcluiuAPreAnaliseAsync(default!, default!, default);
    }

    [Fact]
    public async Task Projetar_AtoIndividualSemReserva_InformaFalso()
    {
        CenarioDaConsultaDosCadastros cenario = new(BancaQueAvaliaCadastrosDeTeste.Criar());
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar());

        CadastroDaBancaDto item = await ProjetarAsync(cenario, cadastro, BancaDePreAnaliseDeTeste.Criar(), []);

        (item.Reservado, item.ReservadoAMim).Should().Be(((bool?)false, (bool?)false));
    }

    private static async Task<CadastroDaBancaDto> ProjetarAsync(CenarioDaConsultaDosCadastros cenario,
        CadastroRecebido cadastro, BancaDaEtapa preAnalise, Guid[] versoesComVotacao)
    {
        Guid versaoId = cadastro.Encaminhamento.VersaoConfiguracaoId;
        ConfiguracaoVigente versao = new(versaoId, 1, ConfiguracaoComPreAnaliseLigadaDeTeste.Com(cenario.Banca, preAnalise),
            null!, null!, null!, null!);
        LeitorDosCadastros leitor = new(cenario.Banca.Id, cenario.Designacao!.Id, new DecisaoNegada(null!, null!, null!), null!)
        {
            VersoesComVotacao = versoesComVotacao,
        };
        ProjecaoDosCadastros projecao = new(cenario.Designacoes, cenario.Numeros, cenario.Identificacao,
            new(cenario.Reader, cenario.Designacoes), TimeProvider.System);
        return (await projecao.ProjetarAsync(leitor, [cadastro], new Dictionary<Guid, ConfiguracaoVigente> { [versaoId] = versao },
            new Dictionary<Guid, string>(), CancellationToken.None)).Single();
    }
}
