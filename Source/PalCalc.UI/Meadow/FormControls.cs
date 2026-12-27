using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Input;
using static Meadow.UI;
namespace Meadow;
internal partial class Planner {
    static readonly ControlTemplate choiceTemplate=(ControlTemplate)XamlReader.Parse("""
    <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="{x:Type ComboBox}">
        <Grid>
          <Border Name="frame" Background="#192731" BorderBrush="#30444F" BorderThickness="1" CornerRadius="7">
            <DockPanel>
              <TextBlock DockPanel.Dock="Right" Text="▾" Foreground="#97ADBF" VerticalAlignment="Center" Margin="2,0,8,1"/>
              <TextBlock Text="{TemplateBinding SelectionBoxItem}" TextTrimming="CharacterEllipsis" VerticalAlignment="Center" Foreground="#F2F7FB" FontSize="13" Margin="9,0,0,1"/>
            </DockPanel>
          </Border>
          <ToggleButton Focusable="False" ClickMode="Press" IsChecked="{Binding IsDropDownOpen,RelativeSource={RelativeSource TemplatedParent},Mode=TwoWay}">
            <ToggleButton.Template><ControlTemplate TargetType="{x:Type ToggleButton}"><Border Background="Transparent"/></ControlTemplate></ToggleButton.Template>
          </ToggleButton>
          <Popup Name="PART_Popup" Placement="Bottom" AllowsTransparency="True" Focusable="False" IsOpen="{Binding IsDropDownOpen, RelativeSource={RelativeSource TemplatedParent},Mode=TwoWay}">
            <Border Background="#10181F" CornerRadius="7" BorderThickness="1" BorderBrush="#335648" Padding="4" MinWidth="{Binding ActualWidth, ElementName=frame}" MaxHeight="297">
              <ScrollViewer CanContentScroll="True" VerticalScrollBarVisibility="Auto" HorizontalScrollBarVisibility="Disabled">
                <ItemsPresenter KeyboardNavigation.DirectionalNavigation="Contained"/>
              </ScrollViewer>
            </Border>
          </Popup>
        </Grid>
        <ControlTemplate.Triggers>
           <Trigger Property="IsMouseOver" Value="True"><Setter Property="BorderBrush" Value="#47F887" TargetName="frame"/></Trigger>
           <Trigger Property="IsKeyboardFocusWithin" Value="True"><Setter Property="BorderBrush" Value="#47F887" TargetName="frame"/></Trigger>
           <Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.43"/></Trigger>
        </ControlTemplate.Triggers>
    </ControlTemplate>
    """);
    static readonly Style choiceItem=(Style)XamlReader.Parse("""
    <Style xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="{x:Type ComboBoxItem}">
      <Setter Property="Foreground" Value="#F2F7FB"/>
      <Setter Property="Template"><Setter.Value>
        <ControlTemplate TargetType="{x:Type ComboBoxItem}">
          <Border Name="item" Padding="9,6" CornerRadius="5" Background="Transparent"><ContentPresenter/></Border>
          <ControlTemplate.Triggers>
            <Trigger Property="IsSelected" Value="True">
              <Setter TargetName="item" Property="Background" Value="#193830"/><Setter Property="Foreground" Value="#47F887"/>
            </Trigger>
            <Trigger Property="IsHighlighted" Value="True"><Setter TargetName="item" Property="Background" Value="#283942"/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value></Setter>
    </Style>
    """);
    static readonly ControlTemplate checkTemplate=(ControlTemplate)XamlReader.Parse("""
    <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="{x:Type CheckBox}">
      <DockPanel Background="Transparent">
        <Border Name="frame" Width="17" Height="17" CornerRadius="4" BorderBrush="#496170" BorderThickness="1" Background="#1A232D">
          <Path Name="mark" Visibility="Hidden" Stroke="#10181F" StrokeThickness="1.8" Data="M 3,7 L 6,10 L 12,4" />
        </Border>
        <ContentPresenter Margin="7,0,0,0" VerticalAlignment="Center" RecognizesAccessKey="True"/>
      </DockPanel>
      <ControlTemplate.Triggers>
        <Trigger Property="IsChecked" Value="True">
          <Setter TargetName="mark" Property="Visibility" Value="Visible"/>
          <Setter TargetName="frame" Property="Background" Value="#47F887"/>
          <Setter TargetName="frame" Property="BorderBrush" Value="#47F887"/>
        </Trigger>
        <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="frame" Property="BorderBrush" Value="#47F887"/></Trigger>
        <Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value=".48"/></Trigger>
      </ControlTemplate.Triggers>
    </ControlTemplate>
    """);
    static readonly ControlTemplate editTemplate=(ControlTemplate)XamlReader.Parse("""
    <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="{x:Type TextBox}">
       <Border Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="1" CornerRadius="7">
          <ScrollViewer Name="PART_ContentHost" HorizontalScrollBarVisibility="Hidden" VerticalScrollBarVisibility="Hidden"/>
       </Border>
    </ControlTemplate>
    """);
}
