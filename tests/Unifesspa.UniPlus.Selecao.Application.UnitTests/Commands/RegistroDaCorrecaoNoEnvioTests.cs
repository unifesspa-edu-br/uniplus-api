namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static FormularioDoEnvioDeTeste;

public sealed class RegistroDaCorrecaoNoEnvioTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RegistrarAsync_EnvioAceito_AplicaSomenteQuandoHaCorrecao(bool comCorrecao)
    {
        CenarioDoEnvioDeTeste cenario = new(PersonasDeTeste.FernandaDrumond, MontarVersaoComItemObrigatorioETermo());
        (await cenario.SubmeterAsync()).IsSuccess.Should().BeTrue();
        ICorrecaoPendenteRepository repositorio = CorrecoesPara(cenario.Inscricao, comCorrecao);
        IAplicacaoDaCorrecaoNoEnvio aplicacao = Substitute.For<IAplicacaoDaCorrecaoNoEnvio>();
        SubmissaoComAplicacaoDeTeste submissao = new(cenario.Inscricoes, cenario.Processos, cenario.Codecs, cenario.UnitOfWork, SubmeterDeTeste.UsuarioComCpf(cenario.Cpf))
        { Consultas = cenario.Consultas, Correcoes = repositorio, Aplicacao = aplicacao };
        Result<ReciboDaInscricaoDto> resultado = await submissao.SubmeterAsync(new SubmeterInscricaoCommand(ProcessoId, cenario.Pedido, PrecondicaoIfMatch.DeTags([cenario.Inscricao.ETag])));
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        await aplicacao.Received(comCorrecao ? 1 : 0).AplicarAsync(cenario.Inscricao.Id, Arg.Any<CorrecoesDaInscricao>(), Arg.Is<IReadOnlySet<Guid>>(ids => ids.Count == 0), Arg.Any<ConfiguracaoAvaliavel>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    private static ICorrecaoPendenteRepository CorrecoesPara(Inscricao inscricao, bool comCorrecao)
    {
        Dictionary<string, Guid> preenchimentos = inscricao.Formulario.FormulariosDasRespostas.FasesDosFormularios.Keys
            .ToDictionary(static codigo => codigo, static _ => Guid.NewGuid(), StringComparer.Ordinal);
        CorrecoesDaInscricao correcoes = new(inscricao.Id, preenchimentos, []);
        if (comCorrecao) correcoes.DoFormulario(preenchimentos.Keys.First(), inscricao.Formulario);
        ICorrecaoPendenteRepository repositorio = Substitute.For<ICorrecaoPendenteRepository>();
        repositorio.ObterDaInscricaoAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns(correcoes);
        return repositorio;
    }
}
