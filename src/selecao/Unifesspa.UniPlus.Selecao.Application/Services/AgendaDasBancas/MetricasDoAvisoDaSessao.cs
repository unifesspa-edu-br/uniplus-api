namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using System.Diagnostics.Metrics;

/// <summary>As métricas do aviso por e-mail das sessões das bancas.</summary>
public sealed class MetricasDoAvisoDaSessao : IDisposable
{
    public const string NomeDoMedidor = "Unifesspa.UniPlus.Selecao";

    private readonly Meter _medidor = new(NomeDoMedidor);
    private readonly Counter<long> _semEndereco;
    private readonly Counter<long> _semPaginaDeAgendamentos;

    public MetricasDoAvisoDaSessao()
    {
        _semEndereco = _medidor.CreateCounter<long>(
            "uniplus.selecao.avisos_da_sessao_sem_endereco", description: "Avisos de sessão da banca que ficaram sem endereço de e-mail válido");
        _semPaginaDeAgendamentos = _medidor.CreateCounter<long>(
            "uniplus.selecao.avisos_da_sessao_sem_pagina_de_agendamentos", description: "Avisos de sessão sem página de agendamentos configurada");
    }

    /// <summary>O medidor das métricas, para quem precisa escutá-lo.</summary>
    public Meter Medidor => _medidor;

    public void SemEndereco() => _semEndereco.Add(1);

    public void SemPaginaDeAgendamentos() => _semPaginaDeAgendamentos.Add(1);

    public void Dispose() => _medidor.Dispose();
}
