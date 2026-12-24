namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDaInscricaoGravada;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class PreenchimentoDaConvocacaoSeparadoDaInscricaoTests(InscricaoDbFixture fixture)
{
    private readonly CenarioDaInscricaoGravada _cenario = new(fixture);

    [Fact(DisplayName = "A inscrição não lê nem altera o formulário preenchido para uma convocação")]
    public async Task Atualizar_InscricaoComPreenchimentoDeConvocacao_NaoLeNemAlteraAsLinhasDele()
    {
        Inscricao inscricao = await GravarInscricaoAsync(comprovanteNumero: null);
        CenarioDaConvocacaoGravada convocacao = new(_cenario);
        await convocacao.GravarPreenchimentoAsync(inscricao.Id);
        List<string> antes = await convocacao.LinhasAsync(inscricao.Id);

        await RegravarComNomeSocialAsync(inscricao.Id, "Fernanda");

        Inscricao lida = await _cenario.LerAsync(inscricao.Id);
        lida.Formulario.Preenchimento.Respostas.Should().ContainKey("NOME_SOCIAL").And.NotContainKey("DADO_DA_CONVOCACAO");
        antes.Should().HaveCount(2);
        (await convocacao.LinhasAsync(inscricao.Id)).Should().BeEquivalentTo(antes);
    }

    [Fact(DisplayName = "O comprovante do envio de uma convocação não entra nos comprovantes da inscrição")]
    public async Task ObterComprovantes_ComEnvioDeConvocacao_DevolveSoOsDaInscricao()
    {
        Inscricao inscricao = await GravarInscricaoAsync(comprovanteNumero: "000931");
        await new CenarioDaConvocacaoGravada(_cenario).GravarComprovanteSemOfertaAsync(inscricao.Id);

        IReadOnlyList<ComprovanteInscricao> gravados = await _cenario.ComprovantesGravadosAsync(inscricao.Id);

        gravados.Should().ContainSingle().Which.ConvocacaoId.Should().BeNull();
    }

    [Fact(DisplayName = "A contagem por oferta continua pelo comprovante da inscrição quando há um envio de convocação mais novo")]
    public async Task Distribuicoes_ComEnvioDeConvocacaoMaisNovo_ContamPeloDaInscricao()
    {
        Inscricao inscricao = await GravarInscricaoAsync(comprovanteNumero: "000932");
        await new CenarioDaConvocacaoGravada(_cenario).GravarComprovanteSemOfertaAsync(inscricao.Id);
        await using UniPlusDbContext contexto = _cenario.CriarDbContext();

        ContagensDasDistribuicoes contagens = await new DistribuicoesDoProcessoReader(contexto).LerAsync(inscricao.ProcessoSeletivoId);

        contagens.Opcoes.Should().ContainSingle().Which.OfertaCursoId.Should().Be(OfertaDoProcesso);
    }

    [Fact(DisplayName = "O formulário enviado só para uma convocação não conta como envio da inscrição")]
    public async Task Envios_SoDeConvocacao_NaoContamNaInscricao()
    {
        Inscricao inscricao = await GravarInscricaoAsync(comprovanteNumero: null);
        await new CenarioDaConvocacaoGravada(_cenario).GravarPreenchimentoAsync(inscricao.Id);
        await using UniPlusDbContext contexto = _cenario.CriarDbContext();

        IReadOnlyList<EnvioDeFormulario> daInscricao = await new EnviosDeFormulario(contexto).PorInscricaoAsync(inscricao.ProcessoSeletivoId, inscricao.Id);

        (await contexto.PreenchimentosDoFormulario.CountAsync(p => p.InscricaoId == inscricao.Id && p.Situacao == SituacaoDoPreenchimento.Enviado)).Should().Be(1);
        daInscricao.Should().BeEmpty();
    }

    [Theory(DisplayName = "O banco recusa preenchimento com a convocação pela metade")]
    [InlineData("convocacao_id = gen_random_uuid()")]
    [InlineData("modalidade_codigo = 'AC'")]
    public async Task Gravar_ConvocacaoPelaMetade_ERecusada(string alteracao)
    {
        Inscricao inscricao = await GravarInscricaoAsync(comprovanteNumero: null);

        Func<Task> gravar = () => _cenario.ExecutarAsync(
            $"UPDATE selecao.preenchimentos_do_formulario SET {alteracao} WHERE inscricao_id = @id", inscricao.Id);

        (await gravar.Should().ThrowAsync<PostgresException>()).Which.ConstraintName
            .Should().Be("ck_preenchimentos_do_formulario_convocacao");
    }

    private async Task<Inscricao> GravarInscricaoAsync(string? comprovanteNumero)
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        inscricao.Salvar(PreenchimentoComNomeSocial("Ariel"), Admitidas, PrecondicaoDe(inscricao)).IsSuccess.Should().BeTrue();
        ComprovanteInscricao[] comprovantes = comprovanteNumero is null ? [] : [Enviar(inscricao, comprovanteNumero).Value!];
        await _cenario.GravarAsync(inscricao, comprovantes);
        return inscricao;
    }

    private async Task RegravarComNomeSocialAsync(Guid inscricaoId, string nomeSocial)
    {
        await using UniPlusDbContext contexto = _cenario.CriarDbContext();
        InscricaoRepository repositorio = _cenario.Repositorio(contexto);
        Inscricao inscricao = (await repositorio.ObterPorIdAsync(inscricaoId))!;
        inscricao.Salvar(PreenchimentoComNomeSocial(nomeSocial), Admitidas, PrecondicaoDe(inscricao)).IsSuccess.Should().BeTrue();
        await repositorio.AtualizarAsync(inscricao);
        await contexto.SaveChangesAsync();
    }
}
