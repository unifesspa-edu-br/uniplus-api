namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static FormularioDoEnvioDeTeste;

public sealed class SubmeterCorrecaoNoFimDoPeriodoTests
{
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public async Task Handle_CorrecaoNoLimiteDoPeriodo_RespeitaFimInclusivo(int ticksDepoisDoFim, bool permitido)
    {
        CenarioDoEnvioDeTeste cenario = new(PersonasDeTeste.FernandaDrumond, MontarVersaoComItemObrigatorioETermo());
        (await cenario.SubmeterAsync()).IsSuccess.Should().BeTrue();
        ICorrecaoPendenteRepository repositorio = CorrecoesPara(cenario.Inscricao);
        SubmissaoDeTeste submissao = new(cenario.Inscricoes, cenario.Processos, cenario.Codecs, cenario.UnitOfWork, SubmeterDeTeste.UsuarioComCpf(cenario.Cpf))
        { Consultas = cenario.Consultas, Correcoes = repositorio, Relogio = new RelogioFixo(DivulgacaoDeTeste.FimDoPeriodo.AddTicks(ticksDepoisDoFim)) };
        Result<ReciboDaInscricaoDto> resultado = await submissao.SubmeterAsync(new SubmeterInscricaoCommand(ProcessoId, cenario.Pedido, PrecondicaoIfMatch.DeTags([cenario.Inscricao.ETag])));
        resultado.IsSuccess.Should().Be(permitido, resultado.Error?.Message);
        if (!permitido) resultado.Error!.Code.Should().Be(InscricaoErrorCodes.ForaDoPeriodo);
    }

    private static ICorrecaoPendenteRepository CorrecoesPara(Inscricao inscricao)
    {
        Dictionary<string, Guid> preenchimentos = inscricao.Formulario.FormulariosDasRespostas.FasesDosFormularios.Keys
            .ToDictionary(static codigo => codigo, static _ => Guid.NewGuid(), StringComparer.Ordinal);
        CorrecoesDaInscricao correcoes = new(inscricao.Id, preenchimentos, []);
        correcoes.DoFormulario(preenchimentos.Keys.First(), inscricao.Formulario);
        ICorrecaoPendenteRepository repositorio = Substitute.For<ICorrecaoPendenteRepository>();
        repositorio.ObterDaInscricaoAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns(correcoes);
        return repositorio;
    }
}
