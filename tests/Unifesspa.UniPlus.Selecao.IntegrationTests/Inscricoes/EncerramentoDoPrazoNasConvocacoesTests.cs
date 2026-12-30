namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using Wolverine;

using static DocumentosDaConvocacaoPelaBordaDeTeste;
using static EncerramentoDaConvocacaoDeTeste;
using static ProcessoComHabilitacaoDeTeste;

/// <summary>
/// Terminado o prazo de uma convocação, os arquivos do último envio dela ficam guardados como apresentados. Pessoas fictícias.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class EncerramentoDoPrazoNasConvocacoesTests(CascadingFixture fixture, HostDoFimDoPrazoNasConvocacoes ambiente)
    : IClassFixture<HostDoFimDoPrazoNasConvocacoes>
{
    private const string ForaDoPrazo = "uniplus.selecao.formulario_processo.envio_fora_do_prazo";
    private static readonly DateTimeOffset DepoisDoFim = FimDoEnvio.AddMinutes(1);
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(30);

    [Fact]
    public async Task ListarProcessosDasConvocacoes_ProcessoOculto_NaoIncluiProcesso()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(ListarProcessosDasConvocacoes_ProcessoOculto_NaoIncluiProcesso));
        await ConvocarEEnviarAsync(candidata);
        (await candidata.ConsultarAsync(db => new EncerramentoDoPrazoRepository(db).ListarProcessosDasConvocacoesAsync(CancellationToken.None)))
            .Should().Contain(candidata.Processo.Id);
        await candidata.ConsultarAsync(async db =>
        {
            ProcessoSeletivo processo = await db.ProcessosSeletivos.SingleAsync(p => p.Id == candidata.Processo.Id);
            processo.MarkAsDeleted("conta-da-equipe", DepoisDoFim);
            return await db.SaveChangesAsync();
        });
        (await candidata.ConsultarAsync(db => new EncerramentoDoPrazoRepository(db).ListarProcessosDasConvocacoesAsync(CancellationToken.None)))
            .Should().NotContain(candidata.Processo.Id);
    }

    [Fact(DisplayName = "A rotina marca os arquivos do envio com o fim do prazo da chamada, e repetir não muda o marco")]
    public async Task Rotina_PrazoTerminado_MarcaComOFimDaChamada()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Rotina_PrazoTerminado_MarcaComOFimDaChamada));
        (Guid convocacao, Guid arquivo) = await ConvocarEEnviarAsync(candidata);
        candidata.IrPara(DepoisDoFim);

        await PedirPelaRotinaAsync(candidata);
        await AguardarEncerradoAsync(candidata, convocacao);

        (await EncerradoEmAsync(candidata, convocacao)).Should().Be(FimDoEnvio);
        candidata.IrPara(DepoisDoFim.AddDays(1));
        (await EncerrarAsync(candidata)).Should().Be(0);
        (await MarcadosAsync(candidata)).Should().Equal(new Dictionary<Guid, DateTimeOffset> { [arquivo] = FimDoEnvio });
    }

    [Fact(DisplayName = "No instante exato do fim o prazo ainda está aberto; logo depois, encerra")]
    public async Task Encerrar_NoInstanteDoFim_SoDepoisDele()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Encerrar_NoInstanteDoFim_SoDepoisDele));
        await ConvocarEEnviarAsync(candidata);

        candidata.IrPara(FimDoEnvio);
        (await EncerrarAsync(candidata)).Should().Be(0);
        (await MarcadosAsync(candidata)).Should().BeEmpty();

        candidata.IrPara(FimDoEnvio.AddSeconds(1));
        (await EncerrarAsync(candidata)).Should().Be(1);
        (await MarcadosAsync(candidata)).Should().ContainSingle();
    }

    [Fact(DisplayName = "Entre o fim do prazo e a rotina, nem a pessoa nem a limpeza apagam o arquivo enviado; depois dela, nem o banco")]
    public async Task Apagar_DepoisDoFim_ArquivoContinuaGuardado()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Apagar_DepoisDoFim_ArquivoContinuaGuardado));
        (Guid convocacao, Guid arquivo) = await ConvocarEEnviarAsync(candidata);
        candidata.IrPara(FimDoEnvio.AddDays(30));

        await ConferirRecusasAsync(
            candidata.RemoverArquivoAsync(convocacao, Habilitacao, arquivo), HttpStatusCode.UnprocessableEntity, (null, ForaDoPrazo));
        await LimparArquivosAsync(candidata);
        await ConferirGuardadoSemMarcaAsync(candidata, arquivo);

        (await EncerrarAsync(candidata)).Should().Be(1);
        await LimparArquivosAsync(candidata);
        Func<Task> apagar = () => candidata.ConsultarAsync(db => db.ArquivosDaApresentacao.Where(a => a.Id == arquivo).ExecuteDeleteAsync());
        (await apagar.Should().ThrowAsync<PostgresException>()).Which.ConstraintName.Should().Be("ck_arquivos_da_apresentacao_retencao");
        (await MarcadosAsync(candidata)).Should().ContainKey(arquivo);
    }

    [Fact(DisplayName = "A chamada excluída não tem mais prazo: o envio dela não se encerra, e a limpeza não apaga o arquivo")]
    public async Task Encerrar_ChamadaExcluida_ArquivoContinuaGuardado()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Encerrar_ChamadaExcluida_ArquivoContinuaGuardado));
        (Guid convocacao, Guid arquivo) = await ConvocarEEnviarAsync(candidata);
        (await ExcluirChamadasAsync(candidata)).Should().Be(1);
        candidata.IrPara(FimDoEnvio.AddDays(30));

        (await EncerrarAsync(candidata)).Should().Be(0);
        await LimparArquivosAsync(candidata);

        (await EncerradoEmAsync(candidata, convocacao)).Should().BeNull();
        await ConferirGuardadoSemMarcaAsync(candidata, arquivo);
    }

    [Fact(DisplayName = "A chamada adiada antes do fim só encerra o envio no fim novo")]
    public async Task Encerrar_ChamadaAdiada_SoNoFimNovo()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Encerrar_ChamadaAdiada_SoNoFimNovo));
        (Guid convocacao, Guid arquivo) = await ConvocarEEnviarAsync(candidata);
        DateTimeOffset novoFim = FimDoEnvio.AddDays(3);
        await AdiarAsync(candidata, convocacao, novoFim);

        candidata.IrPara(DepoisDoFim);
        (await EncerrarAsync(candidata)).Should().Be(0);
        candidata.IrPara(novoFim.AddMinutes(1));
        (await EncerrarAsync(candidata)).Should().Be(1);

        (await MarcadosAsync(candidata)).Should().Equal(new Dictionary<Guid, DateTimeOffset> { [arquivo] = novoFim });
    }

    [Fact(DisplayName = "O encerramento pedido com o fim antigo não grava nada quando a chamada foi adiada nesse meio-tempo")]
    public async Task Encerrar_AdiadaDepoisDoPedido_NaoGrava()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Encerrar_AdiadaDepoisDoPedido_NaoGrava));
        (Guid convocacao, _) = await ConvocarEEnviarAsync(candidata);
        candidata.IrPara(DepoisDoFim);
        Guid envio = (await PendentesAsync(candidata)).Should().ContainSingle().Which.PreenchimentoId;
        await AdiarAsync(candidata, convocacao, FimDoEnvio.AddDays(3));

        await using AsyncServiceScope escopo = candidata.Servicos.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync(new EncerrarPrazoDoPreenchimentoCommand(envio, FimDoEnvio));

        (await EncerradoEmAsync(candidata, convocacao)).Should().BeNull();
        (await MarcadosAsync(candidata)).Should().BeEmpty();
    }

    [Fact(DisplayName = "Quem trocou o arquivo e enviou de novo tem marcados só os do último envio")]
    public async Task Encerrar_EnviouDeNovo_ValeOUltimoEnvio()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Encerrar_EnviouDeNovo_ValeOUltimoEnvio));
        (Guid convocacao, Guid antigo) = await ConvocarEEnviarAsync(candidata);
        Guid novo = (await AnexarVerificadoAsync(candidata, convocacao, DocumentoDeTodos)).Arquivo;
        using (HttpResponseMessage retirado = await candidata.RemoverArquivoAsync(convocacao, Habilitacao, antigo))
        {
            retirado.IsSuccessStatusCode.Should().BeTrue(await retirado.Content.ReadAsStringAsync());
        }

        await EnviarAsync(candidata, convocacao);
        candidata.IrPara(DepoisDoFim);
        (await EncerrarAsync(candidata)).Should().Be(1);

        (await ComprovantesAsync(candidata, convocacao)).Should().HaveCount(2);
        (await MarcadosAsync(candidata)).Keys.Should().Equal(novo);
    }

    [Fact(DisplayName = "A inscrição cancelada não tem o envio encerrado")]
    public async Task Encerrar_InscricaoCancelada_NaoMarca()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Encerrar_InscricaoCancelada_NaoMarca));
        await ConvocarEEnviarAsync(candidata);
        await candidata.CancelarAsync();
        candidata.IrPara(DepoisDoFim);

        (await EncerrarAsync(candidata)).Should().Be(0);
        (await MarcadosAsync(candidata)).Should().BeEmpty();
    }

    [Fact(DisplayName = "O encerramento da inscrição, que a retificação do processo consulta, não inclui os envios das convocações")]
    public async Task Inscricao_EnvioDaConvocacaoPendente_NaoEntra()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(Inscricao_EnvioDaConvocacaoPendente_NaoEntra));
        await ConvocarEEnviarAsync(candidata);
        candidata.IrPara(DepoisDoFim);

        await using AsyncServiceScope escopo = candidata.Servicos.CreateAsyncScope();
        PrazosAEncerrarDoProcesso daInscricao = escopo.ServiceProvider.GetRequiredService<PrazosAEncerrarDoProcesso>();

        (await daInscricao.ListarAsync(candidata.Processo.Id, DepoisDoFim, 100, CancellationToken.None))
            .Should().NotContain(static pendente => pendente.CodigoDoFormulario.Valor == Habilitacao);
        (await PendentesAsync(candidata)).Should().ContainSingle();
    }

    private static async Task ConferirGuardadoSemMarcaAsync(CandidataInscritaDeTeste candidata, Guid arquivo)
    {
        ArquivoDaApresentacao? guardado = await ArquivoAsync(candidata, arquivo);
        guardado.Should().NotBeNull();
        guardado!.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.Verificado);
        guardado.ApresentadoEm.Should().BeNull();
        (await candidata.ConsultarAsync(db => db.ArquivosAApagar.AnyAsync(a => a.ObjectKey.Contains(arquivo.ToString())))).Should().BeFalse();
    }

    private static async Task PedirPelaRotinaAsync(CandidataInscritaDeTeste candidata)
    {
        await using AsyncServiceScope escopo = candidata.Servicos.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync(new EncerrarPrazosDasConvocacoesCommand());
    }

    // Os pedidos da rotina saem pela fila local e se cumprem depois que ela responde.
    private static async Task AguardarEncerradoAsync(CandidataInscritaDeTeste candidata, Guid convocacao)
    {
        using CancellationTokenSource prazo = new(Limite);
        while (await EncerradoEmAsync(candidata, convocacao) is null) await Task.Delay(100, prazo.Token);
    }

    private Task<CandidataInscritaDeTeste> InscreverAsync(string nome) =>
        CandidataInscritaDeTeste.CriarAsync(fixture, Montar(nome), host: ambiente.Host);
}
