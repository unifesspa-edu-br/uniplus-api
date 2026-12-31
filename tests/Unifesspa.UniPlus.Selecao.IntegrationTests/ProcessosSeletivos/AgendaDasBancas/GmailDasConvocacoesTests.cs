namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

[Collection(SalasDaSessaoNoPostgres.Nome)]
public sealed class GmailDasConvocacoesTests(SalasDaSessaoFixture fixture)
{
    [Fact]
    public async Task Ler_RespostaEmNovoEnvio_UsaEnderecoEConfirmacaoDaConvocacao()
    {
        await using AgendaPelaRotaDeTeste agenda = await AgendaPelaRotaDeTeste.CriarNoHostAsync(fixture, fixture.Factory);
        ConvocacaoDaChamada convocacao = await agenda.NovaConvocacaoAsync();
        AtualizacaoDasSalasDaSessaoTests.RegistrarGmail(agenda, convocacao);
        await agenda.Cenario.Contexto.SaveChangesAsync();
        await using AsyncServiceScope escopo = agenda.Servicos.CreateAsyncScope();
        GmailDasConvocacoes leitor = escopo.ServiceProvider.GetRequiredService<GmailDasConvocacoes>();
        (await leitor.LerAsync([convocacao.Id], default))[convocacao.Id].Confirmado.Should().BeTrue();
        await TrocarEnvioAsync(agenda, convocacao);
        GmailDaConvocacao resultado = (await leitor.LerAsync([convocacao.Id], default))[convocacao.Id];
        resultado.Endereco.Should().Be("outra@gmail.com");
        resultado.Confirmado.Should().BeFalse();
    }

    private static async Task TrocarEnvioAsync(AgendaPelaRotaDeTeste agenda, ConvocacaoDaChamada convocacao)
    {
        PreenchimentoDoFormularioRecord anterior = await agenda.Cenario.Contexto.Set<PreenchimentoDoFormularioRecord>()
            .SingleAsync(p => p.ConvocacaoId == convocacao.Id);
        RespostaDaInscricaoRecord resposta = await agenda.Cenario.Contexto.Set<RespostaDaInscricaoRecord>().SingleAsync(r => r.PreenchimentoId == anterior.Id);
        PreenchimentoDoFormularioRecord novo = NovoEnvio(anterior, convocacao);
        agenda.Cenario.Contexto.Set<PreenchimentoDoFormularioRecord>().Add(novo);
        resposta.PreenchimentoId = novo.Id;
        resposta.ValorTexto = "outra@gmail.com";
        await agenda.Cenario.Contexto.SaveChangesAsync();
    }

    private static PreenchimentoDoFormularioRecord NovoEnvio(PreenchimentoDoFormularioRecord anterior, ConvocacaoDaChamada convocacao) => new()
    {
        Id = Guid.NewGuid(),
        InscricaoId = convocacao.InscricaoId,
        ConvocacaoId = convocacao.Id,
        ModalidadeCodigo = anterior.ModalidadeCodigo,
        ModalidadeNome = anterior.ModalidadeNome,
        FormularioCodigo = "CORRECAO",
        FaseChave = anterior.FaseChave,
        VersaoConfiguracaoId = anterior.VersaoConfiguracaoId,
        Motivo = MotivoDoPreenchimento.Formulario,
        Situacao = SituacaoDoPreenchimento.Enviado,
        CreatedAt = DateTimeOffset.UnixEpoch.AddDays(1),
        EnviadoEm = DateTimeOffset.UnixEpoch.AddDays(1),
        EnviadoPor = "conta-de-teste"
    };
}
