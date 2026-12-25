namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class FaseNaVersaoVigenteDoProcesso(
    ConfiguracaoVigenteDoProcesso configuracaoVigente, IProcessoSeletivoRepository processos) : IFaseNaVersaoVigente
{
    public Task TravarProcessoComExclusividadeAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default) =>
        processos.TravarSemImpedirLinhasFilhasAsync(processoSeletivoId, cancellationToken);

    public async Task<Result<FaseNaVersaoVigente>> LerAsync(
        Guid processoSeletivoId, Guid faseId, DateTimeOffset instante, CancellationToken cancellationToken = default)
    {
        Result<(ConfiguracaoVigente Vigente, FaseCronograma Fase)> lida = await configuracaoVigente
            .LerFaseAsync(processoSeletivoId, faseId, instante, cancellationToken).ConfigureAwait(false);
        if (lida.IsFailure)
        {
            return Result<FaseNaVersaoVigente>.ValidationFailure(lida.Errors);
        }

        (ConfiguracaoVigente vigente, FaseCronograma fase) = lida.Value;
        return Result<FaseNaVersaoVigente>.Success(new FaseNaVersaoVigente(
            fase.Chave, fase.OrganizadaEmChamadas, vigente.VersaoConfiguracaoId, Ofertas(vigente.Configuracao.Vagas),
            vigente.Configuracao.Vagas.Fada?.DadoElegibilidadeCodigo, DependeDoVinculo(vigente.Configuracao, faseId)));
    }

    private static bool DependeDoVinculo(ConfiguracaoPublicada configuracao, Guid faseId) =>
        ExigenciasDoVinculoAtivo.FormulariosQueCitam(
            configuracao.Exigencias.DocumentosExigidos,
            configuracao.Coleta.ObrigatoriosDaFase(faseId).Select(static formulario => formulario.Codigo)).Count > 0;

    public async Task<Result<IReadOnlyList<FormularioSemPrazoDeEnvio>>> FormulariosSemPrazoDeEnvioAsync(
        Guid processoSeletivoId,
        Guid faseId,
        DateTimeOffset publicacao,
        DateTimeOffset inicioDoEnvio,
        DateTimeOffset fimDoEnvio,
        CancellationToken cancellationToken = default)
    {
        Result<(ConfiguracaoVigente Vigente, FaseCronograma Fase)> lida = await configuracaoVigente
            .LerFaseAsync(processoSeletivoId, faseId, publicacao, cancellationToken).ConfigureAwait(false);
        return lida.IsFailure
            ? Result<IReadOnlyList<FormularioSemPrazoDeEnvio>>.ValidationFailure(lida.Errors)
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
        Result<(ConfiguracaoVigente Vigente, FaseCronograma Fase)> lida = await configuracaoVigente
            .LerFaseAsync(processoSeletivoId, faseId, instante, cancellationToken).ConfigureAwait(false);

        return lida.IsFailure
            ? Result<long>.ValidationFailure(lida.Errors)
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
}
