namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PareceresDaClassificacao;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.DTOs.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static CenarioDoParecerDaClassificacao;

/// <summary>As recusas saem todas na mesma resposta, menos a de quem deixou de integrar a banca, que sai sozinha; cada conferência só é dispensada quando o que ela usaria já foi recusado.</summary>
public sealed class SequenciaDasRecusasDoParecerTests
{
    private const string Longo = "123456789012345678901";

    [Fact(DisplayName = "A declaração e a versão são recusadas juntas, sem ler o cálculo, o motivo nem as inscrições")]
    public async Task EmitirAsync_VersaoMudou_DispensaCalculoMotivoEPessoas()
    {
        CenarioDoParecerDaClassificacao c = await CriarAsync();
        AtoAutorizadoDaBanca deOutraVersao = new(Guid.NewGuid(), c.Ato.Fase, c.Ato.TipoFaseOrigemId, c.Ato.Vinculos);

        await DeveRecusarAsync(c, c.Comando([0, 0], Guid.Empty, [Longo], calculoId: Guid.Empty, ato: deOutraVersao),
            ("inscricaoIds[1]", ParecerDaInscricaoErrorCodes.InscricoesRepetidas),
            ("itensDescumpridos[0]", ParecerDaClassificacaoErrorCodes.ItensDescumpridosInvalidos),
            ("motivoId", ParecerDaInscricaoErrorCodes.MotivoNaoInformado),
            ("calculoId", ParecerDaClassificacaoErrorCodes.CalculoInformadoInvalido),
            (null, AtoDaBancaErrorCodes.ConfiguracaoMudou));

        await NadaFoiLidoAsync(c);
    }

    [Fact(DisplayName = "Sem o cálculo, não se conferem as pessoas, mas a declaração e o motivo sim")]
    public async Task EmitirAsync_CalculoInexistente_DispensaSoAsPessoas()
    {
        CenarioDoParecerDaClassificacao c = await CriarAsync();
        c.Disponibilizar();

        await DeveRecusarAsync(c, c.Comando([0], Guid.NewGuid(), [""], calculoId: Guid.NewGuid()),
            ("itensDescumpridos[0]", ParecerDaClassificacaoErrorCodes.ItensDescumpridosInvalidos),
            ("calculoId", ParecerDaClassificacaoErrorCodes.CalculoInformadoInvalido),
            ("motivoId", ParecerDaInscricaoErrorCodes.MotivoNaoAceito));
    }

    [Theory(DisplayName = "Sem o cálculo, o motivo declarado na fase ou só numa etapa dela é aceito, e o sentido dele ainda recusa os itens e o texto")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EmitirAsync_CalculoInexistenteComMotivoDaFase_NaoRecusaOMotivo(bool soDaEtapa)
    {
        CenarioDoParecerDaClassificacao c = await CriarAsync();
        c.Disponibilizar();
        Guid motivo = soDaEtapa ? c.Escolher(SentidoDoMotivo.Favoravel, LugarDaDecisao.DaEtapa(c.Etapa.Id)) : c.MotivoFavoravel;

        await DeveRecusarAsync(c, c.Comando([0], motivo, ["3.8"], Texto, calculoId: Guid.NewGuid()),
            ("calculoId", ParecerDaClassificacaoErrorCodes.CalculoInformadoInvalido),
            ("itensDescumpridos", ParecerDaClassificacaoErrorCodes.ItensDescumpridosNaoAdmitidos),
            ("textoComplementar", ParecerDaInscricaoErrorCodes.TextoNaoAdmitidoNoDeferimento));
    }

    [Fact(DisplayName = "Quando nenhum lugar da fase decide a classificação, o motivo informado é recusado junto com o cálculo")]
    public async Task EmitirAsync_FaseSemLugarDaClassificacao_RecusaOMotivo()
    {
        CenarioDoParecerDaClassificacao c = await CriarAsync();
        c.Disponibilizar();
        AtoAutorizadoDaBanca semLugar = new(c.Ato.VersaoConfiguracaoId, c.Ato.Fase, Guid.NewGuid(), c.Ato.Vinculos);

        await DeveRecusarAsync(c, c.Comando([0], ato: semLugar),
            ("calculoId", ParecerDaClassificacaoErrorCodes.CalculoInformadoInvalido),
            ("motivoId", ParecerDaInscricaoErrorCodes.MotivoNaoAceito));
    }

    [Fact(DisplayName = "Com o cálculo substituído, o motivo ainda é conferido e as pessoas não")]
    public async Task EmitirAsync_CalculoSubstituido_ConfereOMotivoEDispensaAsPessoas()
    {
        CenarioDoParecerDaClassificacao c = await CriarAsync();
        c.MaisRecente(Guid.NewGuid());
        c.Disponibilizar();

        await DeveRecusarAsync(c, c.Comando([0], Guid.NewGuid()),
            ("calculoId", ParecerDaClassificacaoErrorCodes.CalculoSubstituido),
            ("motivoId", ParecerDaInscricaoErrorCodes.MotivoNaoAceito));

        await c.Pareceres.DidNotReceiveWithAnyArgs().ObterVigentesAsync(default!, default!, default);
    }

    [Fact(DisplayName = "Com o motivo recusado, só não se confere se ele combina com o resultado: as outras recusas das pessoas saem")]
    public async Task EmitirAsync_MotivoRecusado_DispensaSoOSentido()
    {
        CenarioDoParecerDaClassificacao c = await CriarAsync();

        await DeveRecusarAsync(c, c.Comando([ForaDoCalculo, 1, Eliminada, EliminadaPorOutraCausa], Guid.NewGuid(), ["3.8"], Texto),
            ("motivoId", ParecerDaInscricaoErrorCodes.MotivoNaoAceito),
            ("inscricaoIds[0]", ParecerDaInscricaoErrorCodes.InscricaoNaoDisponivel),
            ("inscricaoIds", ParecerDaClassificacaoErrorCodes.CausasDiferentes));
    }

    [Fact(DisplayName = "O motivo favorável recusa os itens, o texto e quem foi eliminado, tudo junto")]
    public async Task EmitirAsync_MotivoFavoravelComTudoErrado_AcumulaAsRecusas()
    {
        CenarioDoParecerDaClassificacao c = await CriarAsync();

        await DeveRecusarAsync(c, c.Comando([0, Eliminada], c.MotivoFavoravel, ["3.8"], Texto),
            ("itensDescumpridos", ParecerDaClassificacaoErrorCodes.ItensDescumpridosNaoAdmitidos),
            ("textoComplementar", ParecerDaInscricaoErrorCodes.TextoNaoAdmitidoNoDeferimento),
            ("inscricaoIds[1]", ParecerDaInscricaoErrorCodes.MotivoComSentidoIncompativel));
    }

    [Fact(DisplayName = "O parecer repetido sai com a recusa de outra pessoa do pedido, e ninguém é gravado")]
    public async Task EmitirAsync_RepetidoEIndisponivel_RecusaOPedidoInteiro()
    {
        CenarioDoParecerDaClassificacao c = await CriarAsync();
        c.ComVigentes(c.ParecerAnterior(c.Calculo, 1));

        await DeveRecusarAsync(c, c.Comando([ForaDoCalculo, 1, 2]),
            ("inscricaoIds[0]", ParecerDaInscricaoErrorCodes.InscricaoNaoDisponivel),
            ("inscricaoIds[1]", ParecerDaInscricaoErrorCodes.ParecerRepetido));
    }

    [Fact(DisplayName = "O pedido sem inscrição é recusado e nada é gravado")]
    public async Task EmitirAsync_SemInscricao_Recusa()
    {
        CenarioDoParecerDaClassificacao c = await CriarAsync();

        await DeveRecusarAsync(c, c.Comando([]), ("inscricaoIds", ParecerDaInscricaoErrorCodes.SemInscricoes));
    }

    [Fact(DisplayName = "Publicado o resultado do item, a recusa sai entre a do motivo e as das pessoas")]
    public async Task EmitirAsync_ResultadoPublicado_JuntaAsOutras()
    {
        CenarioDoParecerDaClassificacao c = await CriarAsync();
        c.Publicar(c.Calculo.ItemDoEdital);

        await DeveRecusarAsync(c, c.Comando([ForaDoCalculo], Guid.NewGuid()),
            ("motivoId", ParecerDaInscricaoErrorCodes.MotivoNaoAceito),
            (null, ParecerDaInscricaoErrorCodes.ResultadoJaPublicado),
            ("inscricaoIds[0]", ParecerDaInscricaoErrorCodes.InscricaoNaoDisponivel));
    }

    [Fact(DisplayName = "O cálculo substituído de um resultado publicado traz as duas recusas, sem conferir as pessoas")]
    public async Task EmitirAsync_PublicadoESubstituido_AsDuasRecusas()
    {
        CenarioDoParecerDaClassificacao c = await CriarAsync();
        c.Publicar(c.Calculo.ItemDoEdital);
        c.MaisRecente(Guid.NewGuid());

        await DeveRecusarAsync(c, c.Comando([ForaDoCalculo]),
            ("calculoId", ParecerDaClassificacaoErrorCodes.CalculoSubstituido),
            (null, ParecerDaInscricaoErrorCodes.ResultadoJaPublicado));
    }

    [Fact(DisplayName = "Publicado só o resultado de outro item, o parecer é registrado")]
    public async Task EmitirAsync_OutroItemPublicado_Registra()
    {
        CenarioDoParecerDaClassificacao c = await CriarAsync();
        c.Publicar(c.Calculo.ItemDoEdital.Replace("PRELIMINAR", "DEFINITIVO", StringComparison.Ordinal));

        (await c.Emissao().EmitirAsync(c.Comando([0]), Instante, default)).IsSuccess.Should().BeTrue();

        c.Gravados.Should().ContainSingle();
    }

    [Fact(DisplayName = "Do cálculo só se leem as inscrições que a banca alcança")]
    public async Task EmitirAsync_InscricaoForaDoAlcanceDaBanca_NaoEhLidaDoCalculo()
    {
        CenarioDoParecerDaClassificacao c = await CriarAsync();
        c.Disponibilizar(c.Pessoas[1]);

        await c.Emissao().EmitirAsync(c.Comando([0, 1]), Instante, default);

        await c.Calculos.Received(1).LerAsync(
            c.ProcessoId, c.Calculo.Id, Arg.Is<IReadOnlyCollection<Guid>>(lidas => lidas.Single() == c.Pessoas[1]), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Quem deixou de integrar a banca recebe só essa recusa, sem o cálculo, o motivo nem as inscrições serem consultados")]
    public async Task EmitirAsync_DesignacaoPerdida_RecusaSozinha()
    {
        CenarioDoParecerDaClassificacao c = await CriarAsync();
        c.Decidir(ResultadoDoAcesso.Negado);

        await DeveRecusarAsync(c, c.Comando([ForaDoCalculo], Guid.NewGuid(), [Longo]), (null, AtoDaBancaErrorCodes.DesignacaoMudou));

        await NadaFoiLidoAsync(c);
    }

    [Fact(DisplayName = "Acima de mil inscrições, o pedido é recusado antes de qualquer leitura")]
    public async Task EmitirAsync_AcimaDoLimite_NaoLeNada()
    {
        CenarioDoParecerDaClassificacao c = await CriarAsync();
        c.Processos.ClearReceivedCalls();
        EmitirPareceresDaClassificacaoCommand comando = new(c.ProcessoId, c.Ato, c.Calculo.Id,
            new([.. Enumerable.Range(0, InscricoesDoPedidoDeParecer.Limite + 1).Select(static _ => Guid.NewGuid())], c.MotivoFavoravel, null, null));

        await DeveRecusarAsync(c, comando, ("inscricaoIds", ParecerDaInscricaoErrorCodes.LoteAcimaDoLimite));

        c.Processos.ReceivedCalls().Should().BeEmpty();
        c.Acesso.ReceivedCalls().Should().BeEmpty();
    }

    private static async Task NadaFoiLidoAsync(CenarioDoParecerDaClassificacao c)
    {
        await c.Calculos.DidNotReceiveWithAnyArgs().LerAsync(default, default, default!, default);
        await c.Motivos.DidNotReceiveWithAnyArgs().ListarDaVersaoPublicadaAsync(default, default, default);
        await c.Inscricoes.DidNotReceiveWithAnyArgs().ObterResumosAsync(default, default!, default!, default);
    }

    private static async Task DeveRecusarAsync(
        CenarioDoParecerDaClassificacao c, EmitirPareceresDaClassificacaoCommand comando, params (string? Campo, string Codigo)[] esperadas)
    {
        Result<ReciboDosPareceresDto> resultado = await c.Emissao().EmitirAsync(comando, Instante, default);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(esperadas);
        c.Gravados.Should().BeEmpty();
        string mensagens = string.Join('\n', resultado.Errors.Select(static erro => erro.Error.Message));
        mensagens.Should().NotContain(Texto);
        foreach (Guid pessoa in comando.Pedido.Inscricoes.Ids.Take(9))
            mensagens.Should().NotContain(pessoa.ToString());
    }
}
