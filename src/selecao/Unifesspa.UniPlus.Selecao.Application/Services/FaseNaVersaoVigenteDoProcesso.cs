namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class FaseNaVersaoVigenteDoProcesso(
    ConfiguracaoVigenteDoProcesso configuracaoVigente, IProcessoSeletivoRepository processos) : IFaseNaVersaoVigente
{
    public Task TravarProcessoAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default) =>
        processos.TravarParaLeituraAsync(processoSeletivoId, cancellationToken);

    public Task TravarProcessoComExclusividadeAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default) =>
        processos.TravarSemImpedirLinhasFilhasAsync(processoSeletivoId, cancellationToken);

    public async Task<Result<FaseNaVersaoVigente>> LerAsync(
        Guid processoSeletivoId, Guid faseId, DateTimeOffset instante, CancellationToken cancellationToken = default)
    {
        Result<(ConfiguracaoVigente Vigente, FaseCronograma Fase)> lida = await LerFaseAsync(processoSeletivoId, faseId, instante, cancellationToken)
            .ConfigureAwait(false);
        if (lida.IsFailure)
        {
            return Result<FaseNaVersaoVigente>.Failure(lida.Error!);
        }

        (ConfiguracaoVigente vigente, FaseCronograma fase) = lida.Value;
        return Result<FaseNaVersaoVigente>.Success(new FaseNaVersaoVigente(
            fase.Chave, fase.OrganizadaEmChamadas, vigente.VersaoConfiguracaoId, Ofertas(vigente.Configuracao.Vagas),
            vigente.Configuracao.Vagas.Fada?.DadoElegibilidadeCodigo));
    }

    public async Task<Result<IReadOnlyList<FormularioSemPrazoDeEnvio>>> FormulariosSemPrazoDeEnvioAsync(
        Guid processoSeletivoId,
        Guid faseId,
        DateTimeOffset publicacao,
        DateTimeOffset inicioDoEnvio,
        DateTimeOffset fimDoEnvio,
        CancellationToken cancellationToken = default)
    {
        Result<(ConfiguracaoVigente Vigente, FaseCronograma Fase)> lida = await LerFaseAsync(processoSeletivoId, faseId, publicacao, cancellationToken)
            .ConfigureAwait(false);
        return lida.IsFailure
            ? Result<IReadOnlyList<FormularioSemPrazoDeEnvio>>.Failure(lida.Error!)
            : Result<IReadOnlyList<FormularioSemPrazoDeEnvio>>.Success(SemPrazo(
                lida.Value.Vigente.Configuracao, faseId, new JanelaDeTempo(inicioDoEnvio, fimDoEnvio), publicacao));
    }

    public async Task<Result<long>> PessoasDaReservaAsync(
        Guid processoSeletivoId,
        Guid faseId,
        DateTimeOffset instante,
        int numeroDaChamada,
        int vagas,
        CancellationToken cancellationToken = default)
    {
        NumeroDaChamada chamada = NumeroDaChamada.Criar(numeroDaChamada).Value
            ?? throw new ArgumentOutOfRangeException(nameof(numeroDaChamada), "O número da chamada começa em 1.");
        Result<(ConfiguracaoVigente Vigente, FaseCronograma Fase)> lida = await LerFaseAsync(processoSeletivoId, faseId, instante, cancellationToken)
            .ConfigureAwait(false);

        return lida.IsFailure
            ? Result<long>.Failure(lida.Error!)
            : Result<long>.Success(lida.Value.Vigente.Configuracao.CadastroDeReserva.PessoasDaReservaConvocadas(chamada, vagas));
    }

    private static List<FormularioSemPrazoDeEnvio> SemPrazo(
        ConfiguracaoPublicada configuracao, Guid faseId, JanelaDeTempo periodo, DateTimeOffset publicacao) =>
        [.. FormulariosImpedidosNaChamada.Listar(configuracao.Coleta.Formularios, faseId, periodo, publicacao)
            .Select(static impedido => new FormularioSemPrazoDeEnvio(
                impedido.Formulario.Titulo ?? impedido.Formulario.Codigo.Valor,
                impedido.PeloFim ? LimiteDoEnvio.Fim : LimiteDoEnvio.Inicio))];

    private static List<OfertaNaVersaoVigente> Ofertas(VagasDeclaradas vagas) =>
        [.. vagas.DistribuicaoVagas.Select(static distribuicao => new OfertaNaVersaoVigente(
            distribuicao.OfertaCursoOrigemId,
            distribuicao.OfertaCurso!,
            [.. distribuicao.Modalidades.Select(static modalidade => new ModalidadeNaOferta(modalidade.Codigo, modalidade.Nome))]))];

    private async Task<Result<(ConfiguracaoVigente Vigente, FaseCronograma Fase)>> LerFaseAsync(
        Guid processoSeletivoId, Guid faseId, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await configuracaoVigente.LerAsync(processoSeletivoId, instante, cancellationToken)
            .ConfigureAwait(false);
        if (vigente.IsFailure)
        {
            return Result<(ConfiguracaoVigente, FaseCronograma)>.Failure(vigente.Error!);
        }

        FaseCronograma? fase = vigente.Value!.Configuracao.Cronograma.CronogramaFases.FirstOrDefault(item => item.Id == faseId);
        return fase is null
            ? Result<(ConfiguracaoVigente, FaseCronograma)>.Failure(AcessoAoProcesso.NaoEncontrado())
            : Result<(ConfiguracaoVigente, FaseCronograma)>.Success((vigente.Value!, fase));
    }
}
