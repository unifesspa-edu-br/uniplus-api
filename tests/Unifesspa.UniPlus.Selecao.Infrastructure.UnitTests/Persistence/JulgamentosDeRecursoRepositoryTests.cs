namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Ao gravar um ato, só as linhas novas entram, e as já gravadas ficam como estão.</summary>
public sealed class JulgamentosDeRecursoRepositoryTests
{
    [Fact(DisplayName = "O que se acrescenta a um julgamento já gravado entra como linha nova, e nada do que estava gravado muda")]
    public async Task AtoNovo_SoIncluiLinhas()
    {
        using JulgamentoSemBanco teste = new(TipoMotivoDeDecisao.AnaliseDocumental);
        await teste.Repositorio.AdicionarAsync(teste.Julgamento);
        teste.Contexto.ChangeTracker.AcceptAllChanges();
        byte[] jaGravado = teste.Proposta.ResultadoCifrado!;

        PropostaDoJulgamento nova = teste.Julgamento.Propor(JulgamentoSemBanco.Atuacao, new(ItemMelhora: false, []), []).Value!;
        await teste.Repositorio.PrepararGravacaoAsync(teste.Julgamento);

        teste.Contexto.Entry(nova).State.Should().Be(EntityState.Added);
        nova.ResultadoCifrado.Should().NotBeNull();
        teste.Proposta.ResultadoCifrado.Should().BeSameAs(jaGravado);
        teste.Contexto.ChangeTracker.Entries().Where(static linha => linha.State != EntityState.Unchanged).Should().ContainSingle();
    }

    [Fact(DisplayName = "O julgamento novo entra inteiro, com cada parte como linha nova")]
    public async Task JulgamentoNovo_EntraInteiro()
    {
        using JulgamentoSemBanco teste = await JulgamentoSemBanco.DecididoAsync(TipoMotivoDeDecisao.Classificacao, SentidoDoMotivo.Favoravel);

        teste.Contexto.ChangeTracker.Entries().Should().HaveCount(6).And.OnlyContain(static linha => linha.State == EntityState.Added);
    }

    [Fact(DisplayName = "Preparar um julgamento que o contexto não rastreia é erro, porque nada dele seria gravado")]
    public async Task JulgamentoNaoRastreado_Lanca()
    {
        using JulgamentoSemBanco teste = new(TipoMotivoDeDecisao.Classificacao);

        Func<Task> preparar = () => teste.Repositorio.PrepararGravacaoAsync(teste.Julgamento);

        await preparar.Should().ThrowAsync<InvalidOperationException>();
        teste.Contexto.ChangeTracker.Entries().Should().BeEmpty();
    }
}
